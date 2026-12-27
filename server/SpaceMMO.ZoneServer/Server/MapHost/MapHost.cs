using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// One map a zone server hosts: its game state (<see cref="Map"/>) and who sees what on it
/// (<see cref="InterestManager"/>). It turns what happens on the map into packets for the clients that can see it,
/// through the server's sending helpers. All maps of a server run on the server's single game thread.
/// </summary>
public sealed class MapHost : IMapEvents, IInterestEvents
{
    private readonly ZoneServer _server;

    public MapHost(ZoneServer server, MapDefinition definition, EntityIdSource ids)
    {
        _server = server;
        Definition = definition;
        Map = new Map(this, spawners: MapLayout.For(definition), definition: definition, ids: ids,
            oreFields: MapLayout.OreFieldsFor(definition), richOre: MapContents.RichOre(definition))
        {
            SafeZones = true,
            XpFactor = server.XpFactor,
        };
        Interest = new InterestManager(this, Map.Find, map: definition);
    }

    public MapDefinition Definition { get; }
    public Map Map { get; }
    public InterestManager Interest { get; }

    // ---- Map events -> packets ----

    void IMapEvents.ShipSpawned(ShipEntity ship) => Interest.ShipAppeared(ship, _server.NowMs);

    void IMapEvents.ShipMoved(ShipEntity ship)
    {
        // The owner gets its own new course at once (it confirms the client's prediction); the rest at tick end.
        var owner = _server.SessionOf(ship);
        _server.SendToObservers(ship, new EntityMovePacket(ship.Id, ship.Move), except: owner);
        if (owner is not null && owner.Visible.Contains(ship))
            _server.Send(owner, new EntityMovePacket(ship.Id, ship.Move));
    }

    /// <summary>
    /// Everyone who sees the attacker sees the laser; only the pilots of the two ships (or of the pets) and those
    /// locked onto the target learn the damage: the others get it as 0 and show no number.
    /// </summary>
    void IMapEvents.ShotFired(ShipEntity attacker, ShipEntity target, int damage, bool hit)
    {
        var shot = new ShotPacket(attacker.Id, target.Id, damage, hit);
        _server.SendToObservers(attacker, shot, shot with { Damage = 0 }, PilotOf(attacker), PilotOf(target), target.Id);
    }

    void IMapEvents.RocketsFired(ShipEntity attacker, ShipEntity target, int count, ushort seed) =>
        _server.SendToObservers(attacker, new RocketPacket(attacker.Id, target.Id, count, seed));

    /// <summary>
    /// A rocket's (or kamikaze pet's) damage number: only for the pilots of the two ships and those
    /// locked onto the target.
    /// </summary>
    void IMapEvents.RocketHit(int attackerId, ShipEntity target, int damage)
    {
        var attacker = Map.Find(attackerId);
        var attackerPilot = attacker is null ? attackerId : PilotOf(attacker);
        var targetPilot = PilotOf(target);
        var hit = new RocketHitPacket(attackerId, target.Id, damage);
        foreach (var observer in target.Observers)
        {
            var session = (Session)observer;
            if (session.Ship is { } own && (own.Id == attackerPilot || own.Id == targetPilot || own.TargetId == target.Id))
                _server.Enqueue(session, hit);
        }
        // An attacker that does not see its target (a rocket's flown on far away) still learns what it did.
        if (Map.Find(attackerPilot) is { } pilot && _server.SessionOf(pilot) is { } owner && !target.Observers.Contains(owner))
            _server.Enqueue(owner, hit);
    }

    /// <summary>The pilot a ship fights for: itself, or a pet's pilot (an NPC: itself, nobody's session).</summary>
    private static int PilotOf(ShipEntity ship) => ship.IsPet ? ship.OwnerId : ship.Id;

    void IMapEvents.HealthChanged(ShipEntity ship) =>
        _server.SendToObservers(ship, new HealthPacket(ship.Id, ship.Hull, ship.Shield));

    void IMapEvents.ShipDied(ShipEntity ship, ShipEntity? killer)
    {
        _server.SendToObservers(ship, new DeathPacket(ship.Id, killer?.Id ?? 0));
        Interest.ShipGone(ship);
        if (ship.IsPlayer)
            Log.Info($"'{ship.Name}' was destroyed by '{killer?.Name ?? "?"}' on {Definition.Name}.");
    }

    void IMapEvents.ShipLost(ShipEntity ship, HangarResult result) => _server.OnShipLost(ship, result);

    void IMapEvents.ShipRemoved(ShipEntity ship)
    {
        _server.SendToObservers(ship, new EntityDespawnPacket(ship.Id));
        Interest.ShipGone(ship);
    }

    void IMapEvents.CombatStateChanged(ShipEntity ship)
    {
        if (_server.SessionOf(ship) is { } owner)
            _server.Send(owner, new CombatStatePacket(ship.TargetId, ship.Attacking, ship.RocketAttack, ship.MineOreId, Map.WeaponsOn(ship)));
    }

    void IMapEvents.Rewarded(ShipEntity player, int xp, int credits, int eter) =>
        _server.OnRewarded(player, xp, credits, eter);

    void IMapEvents.LootDropped(ShipEntity owner, Loot loot) => _server.OnLootDropped(owner, loot);

    void IMapEvents.LootGone(ShipEntity? owner, Loot loot, bool collected) => _server.OnLootGone(owner, loot, collected);

    void IMapEvents.BlueprintFound(ShipEntity owner, string reference) => _server.OnBlueprintFound(owner, reference);

    void IMapEvents.MaterialsChanged(ShipEntity ship) => _server.OnMaterialsChanged(ship);

    void IMapEvents.ProgressChanged(ShipEntity ship, IReadOnlyCollection<SpaceMMO.Shared.Progression.SkillType> raised,
        IReadOnlyCollection<SpaceMMO.Shared.Economy.ItemType> mastered) =>
        _server.OnProgressChanged(ship, raised, mastered);

    void IMapEvents.CargoFull(ShipEntity ship) => _server.OnCargoFull(ship);

    void IMapEvents.ShipChanged(ShipEntity ship) =>
        _server.SendToObservers(ship, new ShipChangedPacket(ship.Id, ship.Type, ship.Stats.MaxHull,
            ship.Stats.MaxShield, ship.Hull, ship.Shield, ship.Drones));

    void IMapEvents.AmmoChanged(ShipEntity ship, AmmoType type) => _server.OnAmmoChanged(ship, type);

    void IMapEvents.RespawnDue(ShipEntity ship) => _server.OnRespawnDue(this, ship);

    /// <summary>The pilot learns how long its warp takes; those who see the ship only that it gets ready.</summary>
    void IMapEvents.WarpChanged(ShipEntity ship)
    {
        if (_server.SessionOf(ship) is not { } owner) return;
        _server.Send(owner, ship.Warp is { } warp
            ? new WarpStatePacket(WarpPhase.Preparing, warp.Target, warp.StartMs, warp.EndsMs)
            : default);
        _server.SendToObservers(ship, new WarpSignPacket(ship.Id, ship.Warp is not null ? WarpSign.Preparing : WarpSign.None));
    }

    void IMapEvents.WarpBroken(ShipEntity ship)
    {
        if (_server.SessionOf(ship) is { } owner) _server.Send(owner, new NoticePacket("Hasar aldın, warp bozuldu."));
    }

    void IMapEvents.WarpReady(ShipEntity ship, WarpTarget target) => _server.OnWarpReady(ship, target);

    void IMapEvents.PetLost(ShipEntity owner) => _server.OnPetLost(owner);

    void IMapEvents.LaunchersChanged(ShipEntity ship)
    {
        if (_server.SessionOf(ship) is { } owner) _server.Enqueue(owner, ship.LauncherState);
    }

    /// <summary>Everyone on the map sees ore (those who come later get it on arrival, <see cref="OrePackets"/>).</summary>
    void IMapEvents.OreSpawned(Ore ore) => ToEveryone(OrePacketOf(ore));

    /// <summary>The ore goes from everyone's view (its units are already in the hold of whoever mined it).</summary>
    void IMapEvents.OreCollected(ShipEntity collector, Ore ore) => ToEveryone(new OreGonePacket(ore.Id, collector.Id));

    void IMapEvents.Mining(ShipEntity ship, Ore? ore, int cycleMs) =>
        _server.SendToObservers(ship, new MiningPacket(ship.Id, ore?.Id ?? 0, (ushort)cycleMs));

    void IMapEvents.NoMiningTool(ShipEntity ship)
    {
        if (_server.SessionOf(ship) is { } session)
            _server.Enqueue(session, new NoticePacket("Maden kazmak için gemiye maden aracı takmalısın."));
    }

    void IMapEvents.OreVanished(Ore ore) => ToEveryone(new OreGonePacket(ore.Id, 0));

    void IMapEvents.RichOreAppeared(System.Numerics.Vector2 center) =>
        ToEveryone(new NoticePacket($"Haritada değerli bir maden alanı belirdi: {center.X:0}, {center.Y:0}"));

    /// <summary>The ore lying on the map, for a pilot who just arrived.</summary>
    public IEnumerable<OrePacket> OrePackets => Map.Ores.Select(OrePacketOf);

    private static OrePacket OrePacketOf(Ore ore) => new(ore.Id, ore.Type, ore.Position.X, ore.Position.Y, ore.Amount, ore.Rock);

    void IMapEvents.WreckLeft(Wreck wreck)
    {
        ToEveryone(WreckPacketOf(wreck));
        foreach (var ship in Map.Ships)
            if (ship.IsPlayer && ship.Name == wreck.PilotName && _server.SessionOf(ship) is { } owner)
                _server.Enqueue(owner, new NoticePacket($"Enkazın {Definition.Name} haritasında {Map.WreckLifetimeMs / 60_000} dakika kalır; ilk alan alır."));
    }

    void IMapEvents.WreckTaken(ShipEntity taker, Wreck wreck, string reference) => _server.OnWreckTaken(taker, wreck, reference);

    void IMapEvents.WreckGone(Wreck wreck, bool collected) => ToEveryone(new LootGonePacket(wreck.Id, collected));

    /// <summary>The wrecks on the map, for a pilot who just arrived.</summary>
    public IEnumerable<WreckPacket> WreckPackets => Map.Wrecks.Select(WreckPacketOf);

    private static WreckPacket WreckPacketOf(Wreck wreck) => new(wreck.Id, wreck.PilotName, wreck.Ship, wreck.Position.X, wreck.Position.Y);

    private void ToEveryone<T>(T packet) where T : IPacket
    {
        foreach (var ship in Map.Ships)
            if (ship.IsPlayer && _server.SessionOf(ship) is { } session) _server.Enqueue(session, packet);
    }

    // ---- Visibility -> packets ----

    void IInterestEvents.Entered(Observer observer, ShipEntity ship)
    {
        _server.Enqueue((Session)observer, ship.ToSpawnPacket());
        var sign = ship.Warp is not null ? WarpSign.Preparing
            : _server.NowMs - ship.ArrivedMs < WarpRules.ArrivalMs ? WarpSign.Arriving : WarpSign.None;
        if (sign != WarpSign.None) _server.Enqueue((Session)observer, new WarpSignPacket(ship.Id, sign));
    }

    void IInterestEvents.Left(Observer observer, ShipEntity ship) =>
        _server.Enqueue((Session)observer, new EntityDespawnPacket(ship.Id));
}
