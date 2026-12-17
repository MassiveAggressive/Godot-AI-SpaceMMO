using System;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// The player's side of combat: the locked target, whether we are firing, death and respawn, and the XP earned
/// (credits are in the hangar). Commands are sent to the server and shown at once; the server's <see cref="CombatStatePacket"/>
/// has the last word (it clears the target when it dies, refuses invalid ones, and so on).
/// </summary>
[GlobalClass]
public partial class PlayerCombat : Node
{
    public const int NoTarget = 0;

    [Export] public EntityManager Entities { get; set; } = null!;

    public int TargetId { get; private set; } = NoTarget;
    public bool Attacking { get; private set; }
    public bool IsDead { get; private set; }
    /// <summary>Local time when the ship comes back, while <see cref="IsDead"/>.</summary>
    public double RespawnAtLocalMs { get; private set; }
    public long Xp { get; private set; }

    public ShipView? Target => TargetId == NoTarget ? null : Entities.Find(TargetId);

    /// <summary>The ship's launchers and mine layer as the server last told (what is loaded, when the next is ready).</summary>
    public LauncherPacket Launchers { get; private set; }

    /// <summary>Target, attack, death or totals changed.</summary>
    public event Action? Changed;
    public event Action<RewardPacket>? Rewarded;
    /// <summary>The player opened fire on <see cref="Target"/> (click, key or button).</summary>
    public event Action<ShipView>? AttackStarted;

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
    }

    private void OnLaunchers(LauncherPacket launchers) => Launchers = launchers;

    private static LauncherPacket Shift(LauncherPacket state, long shift)
    {
        long At(long ms) => ms == 0 ? 0 : ms + shift;
        return state with
        {
            RocketReadyMs = At(state.RocketReadyMs),
            SalvoNextMs = At(state.SalvoNextMs),
            MineReadyMs = At(state.MineReadyMs),
            TeleportReadyMs = At(state.TeleportReadyMs),
            TeleportAtMs = At(state.TeleportAtMs),
        };
    }

    /// <summary>Locks onto a ship (or clears the lock with <see cref="NoTarget"/>). A new target stops firing.</summary>
    public void Select(int entityId)
    {
        if (!CanAct() || entityId == TargetId) return;
        NetworkClient.Instance.Send(new SelectTargetPacket(entityId));
        Apply(entityId, false);
    }

    public void ClearTarget() => Select(NoTarget);

    public void SetAttack(bool attacking)
    {
        if (!CanAct() || attacking == Attacking) return;
        if (attacking && Target is null) return;
        NetworkClient.Instance.Send(new AttackPacket(attacking));
        Apply(TargetId, attacking);
        if (attacking && Target is { } target) AttackStarted?.Invoke(target);
    }

    public void ToggleAttack() => SetAttack(!Attacking);

    /// <summary>
    /// Launches rockets at the locked target: the reloaded rocket launcher fires one (Space, or its ammunition's
    /// slot), the multi rocket launcher (<see cref="LaunchRocketsPacket.MultiLauncher"/>) fires what it has loaded.
    /// The server decides; lasers are not touched.
    /// </summary>
    public void LaunchRockets(byte launcher = LaunchRocketsPacket.RocketLauncher)
    {
        if (!CanAct() || Target is null) return;
        NetworkClient.Instance.Send(new LaunchRocketsPacket(launcher));
    }

    /// <summary>
    /// Uses the extra of <paramref name="type"/> fitted to the ship, the teleporter to go to <paramref name="mapId"/>
    /// (the server checks it is fitted and ready).
    /// </summary>
    public void UseExtra(SpaceMMO.Shared.Economy.ItemType type, int mapId)
    {
        if (!CanAct()) return;
        NetworkClient.Instance.Send(new UseExtraPacket(type, mapId));
    }

    /// <summary>Lays a mine of <paramref name="type"/> where the ship is (the server checks the mine layer and stock).</summary>
    public void LayMine(SpaceMMO.Shared.Economy.AmmoType type)
    {
        if (!CanAct()) return;
        NetworkClient.Instance.Send(new LayMinePacket(type));
    }

    /// <summary>A click on a ship: the first click locks on, a click on the locked target opens fire.</summary>
    public void OnShipClicked(int entityId)
    {
        if (entityId == TargetId) SetAttack(true);
        else Select(entityId);
    }

    private bool CanAct() => !IsDead && NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;

    private void OnCombatState(CombatStatePacket state) => Apply(state.TargetId, state.Attacking);

    private void OnEntityDied(DeathPacket death)
    {
        if (death.EntityId == NetworkClient.Instance.PlayerEntityId)
        {
            IsDead = true;
            RespawnAtLocalMs = NetworkClient.LocalNowMs + WorldConfig.PlayerRespawnDelayMs;
            Apply(NoTarget, false);
        }
        else if (death.EntityId == TargetId)
            Apply(NoTarget, false); // the server says so too; don't leave a ring on a ship that is gone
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

    private void Apply(int targetId, bool attacking)
    {
        TargetId = targetId;
        Attacking = attacking && targetId != NoTarget;
        Entities.SetSelection(TargetId, Attacking);
        Changed?.Invoke();
    }

    private void Reset()
    {
        TargetId = NoTarget;
        Attacking = false;
        IsDead = false;
        Changed?.Invoke();
    }
}
