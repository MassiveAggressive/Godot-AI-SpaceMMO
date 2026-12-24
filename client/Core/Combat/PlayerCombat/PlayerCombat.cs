using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// The player's side of combat: the locked target (a ship, or ore to mine), whether we are firing, death and respawn, and the XP earned
/// (credits are in the hangar). Commands are sent to the server and shown at once; the server's <see cref="CombatStatePacket"/>
/// has the last word (it clears the target when it dies, refuses invalid ones, and so on).
/// </summary>
[GlobalClass]
public partial class PlayerCombat : Node
{
    public const int NoTarget = 0;

    [Export] public EntityManager Entities { get; set; } = null!;

    public int TargetId { get; private set; } = NoTarget;
    /// <summary>The lasers fire at the target.</summary>
    public bool Attacking { get; private set; }
    /// <summary>The player attacks the target with the rockets, whether the lasers fire or not.</summary>
    public bool RocketAttack { get; private set; }
    /// <summary>The locked ore (0: none). A ship has one target: a ship or some ore.</summary>
    public int OreId { get; private set; }
    /// <summary>The mining tools are on the locked ore (they work while it is in range).</summary>
    public bool Mining { get; private set; }
    /// <summary>The ship attacks its target, with either.</summary>
    public bool Fighting => Attacking || RocketAttack;
    private readonly HashSet<int> _firing = new();
    /// <summary>The weapons that are on, by item id, at the target or on the ore (<see cref="CombatStatePacket.Weapons"/>).</summary>
    public IReadOnlySet<int> Firing => _firing;
    public bool IsDead { get; private set; }
    /// <summary>Local time when the ship comes back, while <see cref="IsDead"/>.</summary>
    public double RespawnAtLocalMs { get; private set; }
    public long Xp { get; private set; }

    public ShipView? Target => TargetId == NoTarget ? null : Entities.Find(TargetId);

    public LootBox? Ore => OreId == NoTarget ? null : Entities.FindOre(OreId);

    /// <summary>The ship's rocket launchers as the server last told (how many, when they are loaded).</summary>
    public LauncherPacket Launchers { get; private set; }

    /// <summary>Target, attack, death or totals changed.</summary>
    public event Action? Changed;
    public event Action<RewardPacket>? Rewarded;
    /// <summary>The player opened fire on <see cref="Target"/> (click, key or button).</summary>
    public event Action<ShipView>? AttackStarted;
    /// <summary>Something to tell the player.</summary>
    public event Action<string>? Hinted;

    public override void _Ready()
    {
        var net = NetworkClient.Instance;
        net.CombatStateChanged += OnCombatState;
        net.EntityDied += OnEntityDied;
        net.EntitySpawned += OnEntitySpawned;
        net.Rewarded += OnRewarded;
        net.Joined += OnJoined;
        net.ConnectionLost += Reset;
        net.LaunchersChanged += OnLaunchers;
        net.OreGone += OnOreGone;
    }

    public override void _ExitTree()
    {
        var net = NetworkClient.Instance;
        net.CombatStateChanged -= OnCombatState;
        net.EntityDied -= OnEntityDied;
        net.EntitySpawned -= OnEntitySpawned;
        net.Rewarded -= OnRewarded;
        net.Joined -= OnJoined;
        net.ConnectionLost -= Reset;
        net.LaunchersChanged -= OnLaunchers;
        net.OreGone -= OnOreGone;
    }

    private void OnLaunchers(LauncherPacket launchers) => Launchers = launchers;

    private static LauncherPacket Shift(LauncherPacket state, long shift) =>
        state with
        {
            Launchers = Array.ConvertAll([.. state.Launchers ?? []],
                launcher => launcher.ReadyMs == 0 ? launcher : launcher with { ReadyMs = launcher.ReadyMs + shift }),
        };

    /// <summary>Locks onto a ship (or clears the lock with <see cref="NoTarget"/>). A new target stops firing.</summary>
    public void Select(int entityId)
    {
        if (!CanAct() || (entityId == TargetId && OreId == NoTarget)) return;
        NetworkClient.Instance.Send(new SelectTargetPacket(entityId));
        Apply(entityId, false, false);
    }

    public void ClearTarget() => Select(NoTarget);

    /// <summary>Starts the lasers, or ceases fire altogether (rockets too).</summary>
    public void SetAttack(bool attacking)
    {
        if (!CanAct() || attacking == Attacking) return;
        if (attacking && Target is null) return;
        NetworkClient.Instance.Send(new AttackPacket(attacking));
        Apply(TargetId, attacking, attacking && RocketAttack);
        if (attacking && Target is { } target) AttackStarted?.Invoke(target);
    }

    /// <summary>Starts or stops attacking with the rockets; the lasers go on as they were.</summary>
    public void SetRocketAttack(bool attacking)
    {
        if (!CanAct() || attacking == RocketAttack) return;
        if (attacking && Target is null) return;
        NetworkClient.Instance.Send(new AttackPacket(attacking, Rockets: true));
        var opening = attacking && !Attacking;
        Apply(TargetId, Attacking, attacking);
        if (opening && Target is { } target) AttackStarted?.Invoke(target);
    }

    /// <summary>
    /// Turns some of the ship's weapons on or off (item ids, <see cref="WeaponsPacket.Drones"/>), leaving the others as
    /// they are: mining tools on the locked ore, lasers and launchers at the target.
    /// </summary>
    public void SetWeapons(IReadOnlyList<int> weapons, bool on)
    {
        if (!CanAct() || weapons.Count == 0 || (on && Target is null && Ore is null)) return;
        NetworkClient.Instance.Send(new WeaponsPacket(on, OreId, weapons));
        if (on) _firing.UnionWith(weapons);
        else _firing.ExceptWith(weapons);
        if (!on) return;
        if (Ore is { } ore)
        {
            if (!Mining && Entities.PlayerShip is { } me && GameVector.Distance(me.GamePosition, ore.GamePosition) > MiningMath.Range)
                Hinted?.Invoke($"Maden menzil dışında: {MiningMath.Range:0} metreden yakına git.");
        }
        else if (!Fighting && Target is { } target) AttackStarted?.Invoke(target);
    }

    /// <summary>Lasers on or off at the target, or the mining tools on the locked ore.</summary>
    public void ToggleAttack()
    {
        if (OreId != NoTarget) SetMining(!Mining);
        else SetAttack(!Attacking);
    }

    /// <summary>Locks onto some ore, letting go of the ship locked before.</summary>
    public void SelectOre(int oreId)
    {
        if (!CanAct() || oreId == OreId) return;
        if (TargetId != NoTarget || Mining) NetworkClient.Instance.Send(new SelectTargetPacket(NoTarget));
        Apply(NoTarget, false, false, oreId);
    }

    /// <summary>Turns the mining tools on the locked ore, or off. They reach only so far: the player flies there.</summary>
    public void SetMining(bool mining)
    {
        if (!CanAct() || mining == Mining || Ore is not { } ore) return;
        NetworkClient.Instance.Send(new CollectOrePacket(mining ? OreId : NoTarget));
        if (mining && !Entities.CanMine) return; // the server says why not
        Apply(NoTarget, false, false, OreId, mining);
        if (mining && Entities.PlayerShip is { } me && GameVector.Distance(me.GamePosition, ore.GamePosition) > MiningMath.Range)
            Hinted?.Invoke($"Maden menzil dışında: {MiningMath.Range:0} metreden yakına git.");
    }

    /// <summary>A click on a ship: the first click locks on, a click on the locked target opens fire.</summary>
    public void OnShipClicked(int entityId)
    {
        if (entityId == TargetId) SetAttack(true);
        else Select(entityId);
    }

    /// <summary>A click on some ore: as on a ship, the first locks on, one on the locked ore starts mining.</summary>
    public void OnOreClicked(int oreId)
    {
        if (oreId == OreId) SetMining(true);
        else SelectOre(oreId);
    }

    private void OnOreGone(OreGonePacket gone)
    {
        if (gone.OreId == OreId) Apply(NoTarget, false, false);
    }

    private bool CanAct() => !IsDead && NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;

    private void OnCombatState(CombatStatePacket state)
    {
        _firing.Clear();
        _firing.UnionWith(state.Weapons ?? []);
        // The server knows only ore that is mined: one merely locked stays locked while there is no other target.
        var ore = state.MineOreId != NoTarget ? state.MineOreId : state.TargetId == NoTarget ? OreId : NoTarget;
        Apply(state.TargetId, state.Attacking, state.RocketAttack, ore, state.MineOreId != NoTarget);
    }

    private void OnEntityDied(DeathPacket death)
    {
        if (death.EntityId == NetworkClient.Instance.PlayerEntityId)
        {
            IsDead = true;
            RespawnAtLocalMs = NetworkClient.LocalNowMs + WorldConfig.PlayerRespawnDelayMs;
            Apply(NoTarget, false, false);
        }
        else if (death.EntityId == TargetId)
            Apply(NoTarget, false, false); // the server says so too; don't leave a ring on a ship that is gone
    }

    private void OnEntitySpawned(EntitySpawnPacket spawn)
    {
        if (spawn.EntityId != NetworkClient.Instance.PlayerEntityId || !IsDead) return;
        IsDead = false;
        Launchers = default;
        Changed?.Invoke();
    }

    /// <summary>Joined or jumped to another map: no target there yet, and the ship is whole again.</summary>
    private void OnJoined(WelcomePacket welcome)
    {
        Xp = welcome.Xp;
        // From another server: the launchers' times move onto its clock until it reports them itself.
        if (NetworkClient.Instance.ClockShiftMs is var shift and not 0) Launchers = Shift(Launchers, (long)shift);
        Reset();
    }

    private void OnRewarded(RewardPacket reward)
    {
        Xp = reward.TotalXp;
        GD.Print($"[Combat] +{reward.Xp} XP, +{reward.Credits} credits (total {Xp} XP, {reward.TotalCredits} credits)");
        Rewarded?.Invoke(reward);
        Changed?.Invoke();
    }

    private void Apply(int targetId, bool attacking, bool rockets, int oreId = NoTarget, bool mining = false)
    {
        TargetId = targetId;
        Attacking = attacking && targetId != NoTarget;
        RocketAttack = rockets && targetId != NoTarget;
        OreId = oreId;
        Mining = mining && oreId != NoTarget;
        if (!Fighting && !Mining) _firing.Clear();
        Entities.SetSelection(TargetId, Fighting, OreId, Mining);
        Changed?.Invoke();
    }

    private void Reset()
    {
        TargetId = NoTarget;
        Attacking = false;
        RocketAttack = false;
        OreId = NoTarget;
        Mining = false;
        _firing.Clear();
        IsDead = false;
        Changed?.Invoke();
    }
}
