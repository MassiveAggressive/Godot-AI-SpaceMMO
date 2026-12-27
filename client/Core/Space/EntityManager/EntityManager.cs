using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Social;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Creates, updates and removes ship views as the server reports entities, and shows combat as it happens:
/// laser bolts, damage numbers, explosions. Everything is dropped when the player is put on a map.
/// </summary>
[GlobalClass]
public partial class EntityManager : Node3D
{
    /// <summary>How long a predicted move may wait for the server's answer, on top of the round trip.</summary>
    private const double PredictionGraceMs = 250;
    /// <summary>A click this close to a ship on screen (in pixels at 720p) picks it.</summary>
    private const float PickRadiusPixels = 36f;

    private static readonly Color PlayerLaserColor = new(0.4f, 1f, 1f);
    private static readonly Color OtherLaserColor = new(0.5f, 1f, 0.5f);
    private static readonly Color NpcLaserColor = new(1f, 0.35f, 0.25f);
    private static readonly Color DamageDealtColor = new(1f, 0.95f, 0.6f);
    private static readonly Color DamageTakenColor = new(1f, 0.35f, 0.3f);
    private static readonly Color MissColor = new(0.75f, 0.75f, 0.8f);
    /// <summary>Others' damage to the player's target: paler than its own.</summary>
    private static readonly Color OthersDamageColor = new(0.8f, 0.8f, 0.7f, 0.85f);

    [Export] public PackedScene ShipScene { get; set; } = null!;
    [Export] public PackedScene LaserScene { get; set; } = null!;
    [Export] public PackedScene DamageNumberScene { get; set; } = null!;
    [Export] public PackedScene ExplosionScene { get; set; } = null!;
    [Export] public SpaceCamera Camera { get; set; } = null!;
    /// <summary>The player's own ship takes its speed and range from here (the server sends only maximums).</summary>
    [Export] public PlayerHangar Hangar { get; set; } = null!;
    /// <summary>Group members are colored, from the player's social state.</summary>
    [Export] public PlayerSocial Social { get; set; } = null!;

    public ShipView? PlayerShip { get; private set; }
    public int Count => _ships.Count;
    public IEnumerable<ShipView> Ships => _ships.Values;

    private readonly Dictionary<int, ShipView> _ships = new();
    private readonly Dictionary<int, LootBox> _loot = new();
    private readonly Dictionary<int, LootBox> _ores = new();
    private readonly Dictionary<int, MiningBeam> _beams = new();
    private int _selectedId;
    private bool _selectedAttacking;
    private int _selectedOre;
    private bool _mining;

    public override void _Ready()
    {
        var net = NetworkClient.Instance;
        net.EntitySpawned += OnEntitySpawned;
        net.EntityMoved += OnEntityMoved;
        net.EntityDespawned += OnEntityDespawned;
        net.ShotFired += OnShotFired;
        net.RocketsFired += OnRocketsFired;
        net.RocketHit += OnRocketHit;
        net.HealthChanged += OnHealthChanged;
        net.EntityDied += OnEntityDied;
        net.ShipChanged += OnShipChanged;
        net.ConnectionLost += Clear;
        net.Joined += OnJoined;
        net.PilotTagChanged += OnPilotTag;
        net.LootDropped += OnLootDropped;
        net.LootGone += OnLootGone;
        net.WreckSpawned += OnWreckSpawned;
        net.OreSpawned += OnOreSpawned;
        net.OreGone += OnOreGone;
        net.Mining += OnMining;
        net.WarpSigned += OnWarpSigned;
        Hangar.Changed += UpdatePlayerStats;
        Social.Changed += UpdateGroupColors;
    }

    public override void _ExitTree()
    {
        var net = NetworkClient.Instance;
        net.EntitySpawned -= OnEntitySpawned;
        net.EntityMoved -= OnEntityMoved;
        net.EntityDespawned -= OnEntityDespawned;
        net.ShotFired -= OnShotFired;
        net.RocketsFired -= OnRocketsFired;
        net.RocketHit -= OnRocketHit;
        net.HealthChanged -= OnHealthChanged;
        net.EntityDied -= OnEntityDied;
        net.ShipChanged -= OnShipChanged;
        net.ConnectionLost -= Clear;
        net.Joined -= OnJoined;
        net.PilotTagChanged -= OnPilotTag;
        net.LootDropped -= OnLootDropped;
        net.LootGone -= OnLootGone;
        net.WreckSpawned -= OnWreckSpawned;
        net.OreSpawned -= OnOreSpawned;
        net.OreGone -= OnOreGone;
        net.Mining -= OnMining;
        net.WarpSigned -= OnWarpSigned;
        Hangar.Changed -= UpdatePlayerStats;
        Social.Changed -= UpdateGroupColors;
    }

    private void OnPilotTag(PilotTagPacket tag) => Find(tag.EntityId)?.SetClanTag(tag.ClanTag);

    private void UpdateGroupColors()
    {
        foreach (var ship in _ships.Values)
            ship.SetGroupMember(ship.Kind == EntityKind.PlayerShip && Social.IsInGroup(ship.ShipName));
    }

    public ShipView? Find(int entityId) => _ships.GetValueOrDefault(entityId);

    /// <summary>The ship (other than the player's own; its pet counts) under a screen point, or null.</summary>
    public ShipView? PickAt(Vector2 screenPoint)
    {
        ShipView? best = null;
        var bestScore = float.MaxValue;
        foreach (var ship in _ships.Values)
        {
            if (ship == PlayerShip) continue;
            var score = PickScore(ship, screenPoint); // nearest relative to size wins
            if (score > 1f || score >= bestScore) continue;
            best = ship;
            bestScore = score;
        }
        return best;
    }

    /// <summary>The loot box or ore under the screen point, if any (nearest to it).</summary>
    public LootBox? LootAt(Vector2 screenPoint)
    {
        var radius = PickRadiusPixels * GetViewport().GetVisibleRect().Size.Y / 720f;
        LootBox? best = null;
        var bestDistance = float.MaxValue;
        foreach (var box in _ores.Count == 0 ? _loot.Values : System.Linq.Enumerable.Concat(_loot.Values, _ores.Values))
        {
            var middle = box.GlobalPosition;
            if (Camera.IsPositionBehind(middle)) continue;
            var distance = Camera.UnprojectPosition(middle).DistanceTo(screenPoint);
            var reach = box.ClickRadius > 0f
                ? Mathf.Max(radius, Camera.UnprojectPosition(middle + Camera.GlobalBasis.X * box.ClickRadius).DistanceTo(Camera.UnprojectPosition(middle)))
                : radius;
            if (distance > reach || distance >= bestDistance) continue;
            best = box;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>
    /// True if the screen point is on the player's own ship, where a press gives no course: the same circle as
    /// <see cref="PickAt"/>'s, shrunk to <see cref="OwnShipArea"/> (a press close beside the ship still moves it);
    /// <paramref name="within"/> above 1 widens it (to keep a held pointer on the ship).
    /// </summary>
    public bool IsOnPlayerShip(Vector2 screenPoint, float within = 1f) =>
        PlayerShip is { } me && PickScore(me, screenPoint) <= within * OwnShipArea;

    /// <summary>The share of the picking circle that counts as on the player's own ship.</summary>
    private const float OwnShipArea = 0.6f;

    /// <summary>
    /// Distance from the ship's middle on screen relative to its size on screen (at least
    /// <see cref="PickRadiusPixels"/>, so a click anywhere on a close-up ship hits it); 1 or less is on the ship.
    /// </summary>
    private float PickScore(ShipView ship, Vector2 screenPoint)
    {
        if (Camera.IsPositionBehind(ship.GlobalPosition)) return float.MaxValue;
        var minRadius = PickRadiusPixels * GetViewport().GetVisibleRect().Size.Y / 720f;
        var center = Camera.UnprojectPosition(ship.GlobalPosition);
        var radius = Mathf.Max(minRadius,
            Camera.UnprojectPosition(ship.GlobalPosition + Camera.GlobalBasis.X * ship.Radius).DistanceTo(center));
        return center.DistanceTo(screenPoint) / radius;
    }

    /// <summary>Shows the ring under the locked target, a ship or some ore (red while firing or mining).</summary>
    public void SetSelection(int entityId, bool attacking, int oreId, bool mining)
    {
        if (_selectedOre != oreId) FindOre(_selectedOre)?.SetSelected(false, false);
        _selectedOre = oreId;
        _mining = mining;
        FindOre(oreId)?.SetSelected(true, mining);
        if (_selectedId != entityId) Find(_selectedId)?.SetSelected(false, false);
        _selectedId = entityId;
        _selectedAttacking = attacking;
        Find(entityId)?.SetSelected(true, attacking);
        UpdatePlayerFacing();
    }

    /// <summary>While firing or mining, the player's ship keeps its nose on the target, in range or not.</summary>
    private void UpdatePlayerFacing()
    {
        if (PlayerShip is not { } player) return;
        player.FaceTarget = _selectedAttacking ? Find(_selectedId) : null;
        player.FaceOre = _mining ? FindOre(_selectedOre)?.GamePosition : null;
    }

    /// <summary>Moves the player's ship right away; the server's answer follows.</summary>
    public void PredictPlayerMove(GameVector target) =>
        PlayerShip?.PredictMoveTo(target, NetworkClient.Instance.RttMs + PredictionGraceMs);

    private void OnEntitySpawned(EntitySpawnPacket spawn)
    {
        if (_ships.TryGetValue(spawn.EntityId, out var existing))
        {
            existing.SetServerMove(spawn.Move);
            existing.SetHealth(spawn.Hull, spawn.Shield);
            return;
        }

        var isPlayer = spawn.EntityId == NetworkClient.Instance.PlayerEntityId;
        var ship = ShipScene.Instantiate<ShipView>();
        AddChild(ship);
        ship.Setup(spawn, isPlayer);
        ship.SetGroupMember(spawn.Kind == EntityKind.PlayerShip && Social.IsInGroup(spawn.Name));
        _ships.Add(spawn.EntityId, ship);
        if (spawn.EntityId == _selectedId) ship.SetSelected(true, _selectedAttacking);

        if (isPlayer)
        {
            PlayerShip = ship;
            Camera.Follow(ship);
            UpdatePlayerStats();
        }
        UpdatePlayerFacing(); // the target (or the player's own ship) may have just come into view
        if (isPlayer || NetworkClient.Instance.Verbose) // ships come and go with the view; log only on request
            GD.Print($"[Entities] Spawn {spawn.EntityId} '{spawn.Name}'{(isPlayer ? " (you)" : "")}. Visible: {_ships.Count}.");
    }

    private void OnEntityMoved(EntityMovePacket move)
    {
        if (!_ships.TryGetValue(move.EntityId, out var ship)) return;
        ship.SetServerMove(move.Move);
        if (NetworkClient.Instance.Verbose && !ship.IsPlayer)
            GD.Print($"[Entities] Move {move.EntityId} -> ({move.Move.To.X:F0}, {move.Move.To.Y:F0})");
    }

    private void OnWarpSigned(WarpSignPacket sign) => Find(sign.EntityId)?.SetWarpSign(sign.Sign);

    private void OnEntityDespawned(int entityId)
    {
        // It set off, or it went out of view on its way there.
        if (Find(entityId) is { IsWarping: true } leaving) WarpGlow.Burst(this, leaving.GlobalPosition, leaving.Radius);
        if (Remove(entityId) && NetworkClient.Instance.Verbose)
            GD.Print($"[Entities] Despawn {entityId}. Visible: {_ships.Count}.");
    }

    private void OnShotFired(ShotPacket shot)
    {
        if (!_ships.TryGetValue(shot.AttackerId, out var attacker) || !_ships.TryGetValue(shot.TargetId, out var target))
            return;

        if (!attacker.IsPlayer) attacker.FaceAfterShot(target); // the player's own ship faces its target already
        var color = attacker.Kind == EntityKind.Npc ? NpcLaserColor
            : attacker.IsPlayer ? PlayerLaserColor : OtherLaserColor;
        var text = shot.Hit ? $"-{shot.Damage}" : "Iska";
        // Numbers for the shots of the player and its pet, those at them, and any at its locked target (the server
        // sends the others' damage as 0 anyway); others' damage to the target is paler.
        var mine = IsMine(attacker) || IsMine(target);
        var textColor = !shot.Hit ? MissColor : target.IsPlayer ? DamageTakenColor : mine ? DamageDealtColor : OthersDamageColor;
        mine |= target.EntityId == _selectedId;
        // A hit on the player's own shield (or its pet's) flashes where the shot comes in.
        var shielded = shot.Hit && IsMine(target) && target.ShieldPoints > 0;
        var from = attacker.GlobalPosition;

        // Shown even when the shot destroyed the target (its ship is gone by the time the bolt lands).
        Action<Vector3> land = landed =>
        {
            if (shielded && IsInstanceValid(target)) FlashShield(target, from);
            if (!mine) return;
            var number = DamageNumberScene.Instantiate<DamageNumber>();
            AddChild(number);
            number.Pop(landed with { Y = 0f }, text, textColor); // ships fly on the Y = 0 plane
        };
        if (attacker.MuzzleCount == 0) AddBolt().Launch(from, target, color, land);
        // The shot is all the ship's lasers together: a bolt from each weapon its model shows, one number.
        for (var i = 0; i < attacker.MuzzleCount; i++)
            AddBolt().LaunchFromMuzzle(attacker, i, target, color, i == 0 ? land : null);
    }

    private LaserBolt AddBolt()
    {
        var bolt = LaserScene.Instantiate<LaserBolt>();
        AddChild(bolt);
        return bolt;
    }

    /// <summary>Guided rockets leave the attacker at their launch angles (from the packet's seed), one after another, each from where the ship is then.</summary>
    private void OnRocketsFired(RocketPacket rockets)
    {
        if (!_ships.TryGetValue(rockets.AttackerId, out var attacker) || !_ships.TryGetValue(rockets.TargetId, out var target))
            return;
        if (!attacker.IsPlayer) attacker.FaceAfterShot(target);
        for (var i = 0; i < rockets.Count; i++)
        {
            var rocket = new GuidedRocket();
            AddChild(rocket);
            rocket.Launch(attacker, target, RocketFlight.LaunchAngle(rockets.Seed, i, rockets.Count), i * RocketFlight.SalvoGapMs / 1000f,
                at =>
                {
                    var blast = ExplosionScene.Instantiate<Explosion>();
                    AddChild(blast);
                    blast.Play(at, 2.5f);
                });
        }
    }

    private void FlashShield(ShipView ship, Vector3 from)
    {
        var flash = new ShieldFlash();
        AddChild(flash);
        flash.Play(ship, ship.Radius, from);
    }

    /// <summary>A creature the player or its pet destroyed (its name).</summary>
    public event Action<string>? NpcDestroyed;

    /// <summary>The player's own ship or its pet.</summary>
    private static bool IsMine(ShipView ship) => ship.IsPlayer || ship.IsOwnPet;

    private void OnRocketHit(RocketHitPacket hit)
    {
        if (!_ships.TryGetValue(hit.TargetId, out var target)) return;
        // The server sends it only to the pilots of the two ships and those locked onto the target.
        var attackerMine = _ships.TryGetValue(hit.AttackerId, out var attacker) && IsMine(attacker)
                           || hit.AttackerId == NetworkClient.Instance.PlayerEntityId;
        if (!attackerMine && !IsMine(target) && hit.TargetId != _selectedId) return;
        var missed = hit.Damage == 0; // a rocket that missed (accuracy skill)
        if (!missed && IsMine(target) && target.ShieldPoints > 0 && attacker is not null) FlashShield(target, attacker.GlobalPosition);
        var number = DamageNumberScene.Instantiate<DamageNumber>();
        AddChild(number);
        number.Pop(target.GlobalPosition with { Y = 0f }, missed ? "Iska" : $"-{hit.Damage}",
            missed ? MissColor : target.IsPlayer ? DamageTakenColor : attackerMine || IsMine(target) ? DamageDealtColor : OthersDamageColor);
    }

    private void OnShipChanged(ShipChangedPacket change)
    {
        if (Find(change.EntityId) is not { } ship) return;
        ship.ApplyChange(change);
        if (ship == PlayerShip) UpdatePlayerStats();
    }

    private void UpdatePlayerStats()
    {
        if (PlayerShip is not null && Hangar.State is { } state) PlayerShip.SetOwnStats(LoadoutMath.Compute(state));
    }

    private void OnHealthChanged(HealthPacket health) => Find(health.EntityId)?.SetHealth(health.Hull, health.Shield);

    private void OnEntityDied(DeathPacket death)
    {
        if (!_ships.TryGetValue(death.EntityId, out var ship)) return;

        var explosion = ExplosionScene.Instantiate<Explosion>();
        AddChild(explosion);
        explosion.Play(ship.GlobalPosition, Mathf.Clamp(ship.Radius * 1.6f, 5f, 24f));

        var killer = Find(death.KillerId);
        if (ship.Kind == EntityKind.Npc && killer is not null && IsMine(killer)) NpcDestroyed?.Invoke(ship.ShipName);
        GD.Print($"[Entities] {ship.ShipName} ({death.EntityId}) destroyed" +
                 (killer is null ? "." : $" by {killer.ShipName} ({killer.EntityId})."));
        Remove(death.EntityId);
    }

    private bool Remove(int entityId)
    {
        if (!_ships.Remove(entityId, out var ship)) return false;
        if (ship == PlayerShip)
        {
            PlayerShip = null;
            Camera.Follow(null);
        }
        ship.QueueFree();
        return true;
    }

    /// <summary>A new map (or a first join): what was seen before is gone; the server sends the new view next.</summary>
    private void OnJoined(WelcomePacket welcome) => Clear();

    /// <summary>Loot boxes the player may collect and the wrecks on the map.</summary>
    public IEnumerable<LootBox> LootBoxes => _loot.Values;

    private void OnLootDropped(LootPacket loot)
    {
        if (_loot.ContainsKey(loot.LootId)) return;
        var at = new GameVector(loot.X, loot.Y);
        var box = new LootBox { LootId = loot.LootId, Blueprint = loot.Blueprint, GamePosition = at, Name = $"Loot{loot.LootId}" };
        AddChild(box);
        box.Position = WorldCoords.ToGodot(at, -LootBox.Depth);
        _loot[loot.LootId] = box;
    }

    /// <summary>A wreck is collected like a box, by anyone, and shares the boxes' ids.</summary>
    private void OnWreckSpawned(WreckPacket wreck)
    {
        if (_loot.ContainsKey(wreck.WreckId)) return;
        var at = new GameVector(wreck.X, wreck.Y);
        var box = new LootBox { LootId = wreck.WreckId, WreckOf = wreck.PilotName, WreckShip = wreck.Ship, GamePosition = at, Name = $"Wreck{wreck.WreckId}" };
        AddChild(box);
        box.Position = WorldCoords.ToGodot(at, -LootBox.Depth);
        _loot[wreck.WreckId] = box;
    }

    private void OnLootGone(LootGonePacket gone)
    {
        if (!_loot.Remove(gone.LootId, out var box)) return;
        box.QueueFree();
    }

    /// <summary>Ore crystals on the map, by id.</summary>
    public IEnumerable<LootBox> Ores => _ores.Values;

    private void OnOreSpawned(OrePacket ore)
    {
        if (_ores.TryGetValue(ore.OreId, out var known))
        {
            known.OreAmount = ore.Amount; // someone took part of it
            return;
        }
        var at = new GameVector(ore.X, ore.Y);
        var crystal = new LootBox { OreId = ore.OreId, Ore = ore.Ore, OreAmount = ore.Amount, Rock = ore.Rock, GamePosition = at, Name = $"Ore{ore.OreId}" };
        AddChild(crystal);
        crystal.Position = WorldCoords.ToGodot(at, -LootBox.Depth);
        _ores[ore.OreId] = crystal;
    }

    /// <summary>A ship starts a mining cycle, or stopped mining.</summary>
    private void OnMining(MiningPacket mining)
    {
        var beam = _beams.GetValueOrDefault(mining.ShipId);
        if (!IsInstanceValid(beam) || beam!.IsQueuedForDeletion()) beam = null;
        if (Find(mining.ShipId) is not { } ship || !_ores.TryGetValue(mining.OreId, out var rock))
        {
            beam?.QueueFree();
            _beams.Remove(mining.ShipId);
            return;
        }
        if (beam is null)
        {
            beam = new MiningBeam { Ship = ship, Name = $"Beam{mining.ShipId}" };
            beam.Renew(rock, mining.CycleMs);
            AddChild(beam);
            _beams[mining.ShipId] = beam;
        }
        else beam.Renew(rock, mining.CycleMs);
    }

    public LootBox? FindOre(int oreId) => _ores.GetValueOrDefault(oreId);

    /// <summary>The player's ship has a mining tool that works, and room for what it brings.</summary>
    public bool CanMine => Hangar.State is { CargoRoom: > 0 } hangar && System.Linq.Enumerable.Any(MiningMath.Tools(hangar));

    private void OnOreGone(OreGonePacket gone)
    {
        if (!_ores.Remove(gone.OreId, out var crystal)) return;
        crystal.QueueFree();
    }

    private void Clear()
    {
        foreach (var beam in _beams.Values)
            if (IsInstanceValid(beam)) beam.QueueFree();
        _beams.Clear();
        foreach (var crystal in _ores.Values) crystal.QueueFree();
        _ores.Clear();
        foreach (var ship in _ships.Values) ship.QueueFree();
        _ships.Clear();
        foreach (var box in _loot.Values) box.QueueFree();
        _loot.Clear();
        PlayerShip = null;
        _selectedId = PlayerCombat.NoTarget;
        _selectedOre = PlayerCombat.NoTarget;
        _mining = false;
        Camera.Follow(null);
    }
}
