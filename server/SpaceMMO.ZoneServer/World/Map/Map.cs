using System.Numerics;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Game state of one map (<see cref="Definition"/>), without any networking: the server feeds it commands and
/// <see cref="Update"/> calls, and it reports every change through <see cref="IMapEvents"/>. Times are server
/// milliseconds.
/// <para>
/// With <see cref="StationSafeZone"/> the base station (if the map has one) is a safe zone: nobody fires from it or
/// at a player in it, and aggressive NPCs ignore players there.
/// </para>
/// <para>
/// Players may fire at each other only where <see cref="MapDefinition.PvpAllowed"/>, and only at other factions.
/// A player destroyed anywhere but on one of its faction's base maps is not brought back here: see
/// <see cref="IMapEvents.RespawnDue"/>.
/// </para>
/// </summary>
public sealed class Map
{
    private const int RegenStepMs = 1000;

    private readonly Dictionary<int, ShipEntity> _ships = new();
    private readonly List<NpcSpawner> _spawners;
    private readonly IMapEvents _events;
    private readonly List<ShipEntity> _updateBuffer = new();
    private readonly List<Rocket> _rockets = new();
    private readonly List<Mine> _mines = new();
    private readonly List<Loot> _loot = new();
    private int _nextLootId = 1;
    private readonly List<Ore> _ores = new();
    private readonly List<OreField> _oreFields;
    private int _nextOreId = 1;

    /// <summary>How close the owner must fly to a loot box to collect it.</summary>
    public const float LootPickupRange = 1.5f;
    /// <summary>How long a loot box waits for its owner.</summary>
    public const int LootLifetimeMs = 60_000;
    private long _lastRocketStepMs = -1;
    private readonly EntityIdSource _ids;

    /// <param name="definition">The map (default: <see cref="MapCatalog.Default"/>).</param>
    /// <param name="ids">Entity ids, shared by all maps of a server (default: this map's own).</param>
    /// <param name="oreFields">Where ore crystals grow (none by default).</param>
    public Map(IMapEvents events, Random? random = null, IEnumerable<SpawnerConfig>? spawners = null,
        MapDefinition? definition = null, EntityIdSource? ids = null, IEnumerable<OreFieldConfig>? oreFields = null)
    {
        _oreFields = (oreFields ?? []).Select(config => new OreField(config)).ToList();
        _events = events;
        Random = random ?? new Random();
        Definition = definition ?? MapCatalog.Default;
        var gates = Definition.Gates.Select(gate => gate.Position).ToList();
        _spawners = (spawners ?? []).Select(config => new NpcSpawner(config, gates)).ToList();
        _ids = ids ?? new EntityIdSource();
    }

    public MapDefinition Definition { get; }
    public Random Random { get; }

    /// <summary>Whether the station (<see cref="WorldConfig.StationPosition"/>) is a safe zone. Off in most tests.</summary>
    public bool StationSafeZone { get; init; }

    /// <summary>True if <paramref name="ship"/> is protected by the safe zone right now.</summary>
    public bool IsInSafeZone(ShipEntity ship, long nowMs) =>
        StationSafeZone && Definition.IsAtStation(ship.PositionAt(nowMs));

    /// <summary>
    /// True if <paramref name="ship"/> is at a jump gate: NPCs do not pick it there and leave it alone unless it
    /// fired at them (<see cref="NpcBrain"/>).
    /// </summary>
    public bool IsAtGate(ShipEntity ship, long nowMs) => Definition.GateInRange(ship.PositionAt(nowMs)) is not null;

    /// <summary>
    /// Whether <paramref name="ship"/> may fire at <paramref name="target"/> at all on this map (safe zones aside):
    /// NPCs and players fight each other everywhere; players fight players only on PvP maps and of other factions. A
    /// pilot may also fire at its own pet. NPCs never fire at pets.
    /// </summary>
    public bool MayAttack(ShipEntity ship, ShipEntity target) =>
        !ship.IsPlayerSide ? !target.IsPet
        : !target.IsPlayerSide || (Definition.PvpAllowed && ship.Faction != target.Faction)
          || (target.IsPet && target.OwnerId == ship.Id);

    /// <summary>All ships, including destroyed player ships waiting to respawn.</summary>
    public IReadOnlyCollection<ShipEntity> Ships => _ships.Values;

    public IEnumerable<ShipEntity> AliveShips => _ships.Values.Where(ship => !ship.IsDead);

    public ShipEntity? Find(int entityId) => entityId == 0 ? null : _ships.GetValueOrDefault(entityId);

    /// <summary>Rockets in flight.</summary>
    public int RocketsInFlight => _rockets.Count;

    // ---- Spawning ----

    /// <summary>
    /// Places a player ship at <paramref name="position"/> (where the pilot logged out, or a gate's exit) or, without
    /// one, at a random point near the spawn center. The ship and its values come from <paramref name="hangar"/> (a
    /// new pilot's starter kit if null). It arrives fully repaired unless <paramref name="health"/> says otherwise
    /// (a jump keeps the damage).
    /// </summary>
    public ShipEntity SpawnPlayerShip(string name, long nowMs, Vector2? position = null, HangarState? hangar = null,
        Faction faction = default, (int Hull, int Shield)? health = null, string clanTag = "")
    {
        hangar ??= HangarState.CreateStarter();
        var ship = new ShipEntity(_ids.Next(), EntityKind.PlayerShip, hangar.ActiveShip, name,
            MoveState.Stationary(position is { } at ? WorldConfig.ClampToMap(at) : RandomSpawnPoint(), nowMs),
            LoadoutMath.Compute(hangar))
        {
            Hangar = hangar,
            Faction = faction,
            ClanTag = clanTag,
            ShieldConfig = hangar.ActiveConfig,
            ArrivedMs = nowMs,
        };
        if (health is var (hull, shield))
        {
            ship.Hull = Math.Clamp(hull, 1, ship.Stats.MaxHull);
            ship.Shield = Math.Clamp(shield, 0, ship.Stats.MaxShield);
        }
        _ships.Add(ship.Id, ship);
        _events.ShipSpawned(ship);
        if (hangar.Pet is { Out: true }) SpawnPet(ship, nowMs);
        return ship;
    }

    /// <summary>
    /// How long (ms) until <paramref name="ship"/> may use a gate: <see cref="WorldConfig.GateCooldownMs"/> after it
    /// came onto this map, so a jump is not followed at once by another one back (0: now).
    /// </summary>
    public static long GateReadyInMs(ShipEntity ship, long nowMs) =>
        Math.Max(0, ship.ArrivedMs + WorldConfig.GateCooldownMs - nowMs);

    // ---- Pet ----

    /// <summary>The pilot's pet out in space, if any.</summary>
    public ShipEntity? PetOf(ShipEntity owner) => owner.PetId == 0 ? null : Find(owner.PetId);

    /// <summary>
    /// Launches the pilot's pet (<paramref name="launch"/>) next to its ship, or calls it back. Refused without a pet
    /// or while the ship is destroyed; a destroyed pet is repaired at once.
    /// </summary>
    public HangarError LaunchPet(ShipEntity owner, bool launch, long nowMs)
    {
        if (owner.Hangar?.Pet is not { } pet) return HangarError.NoPet;
        if (!launch)
        {
            pet.Out = false;
            RemovePet(owner);
            return HangarError.None;
        }
        if (owner.IsDead) return HangarError.ShipDestroyed;
        pet.Out = true;
        if (owner.PetId == 0) SpawnPet(owner, nowMs);
        return HangarError.None;
    }

    /// <summary>Takes over the pet's values after its pilot's hangar or ship changed (hull and shield kept within them).</summary>
    public void RefreshPet(ShipEntity owner)
    {
        if (PetOf(owner) is not { } pet || owner.Hangar is not { } hangar) return;
        var stats = PetCatalog.Stats(hangar, owner.Stats.Speed);
        if (stats == pet.Stats) return;
        var grew = stats.MaxHull > pet.Stats.MaxHull;
        pet.Stats = stats;
        pet.Hull = grew ? stats.MaxHull : Math.Min(pet.Hull, stats.MaxHull);
        pet.Shield = Math.Min(pet.Shield, stats.MaxShield);
        _events.ShipChanged(pet);
    }

    private void SpawnPet(ShipEntity owner, long nowMs)
    {
        var hangar = owner.Hangar!;
        var from = owner.PositionAt(nowMs);
        var pet = new ShipEntity(_ids.Next(), EntityKind.Pet, ShipType.Pet, $"{owner.Name} · {PetCatalog.Name}",
            MoveState.Stationary(WorldConfig.ClampToMap(from + PetBrain.FollowOffset(owner, nowMs)), nowMs),
            PetCatalog.Stats(hangar, owner.Stats.Speed))
        {
            Faction = owner.Faction,
            OwnerId = owner.Id,
            PetBrain = new PetBrain(Random.Next()),
        };
        owner.PetId = pet.Id;
        _ships.Add(pet.Id, pet);
        _events.ShipSpawned(pet);
    }

    /// <summary>Takes the pilot's pet off the map (called back, the pilot left or was destroyed).</summary>
    private void RemovePet(ShipEntity owner)
    {
        if (PetOf(owner) is not { } pet)
        {
            owner.PetId = 0;
            return;
        }
        owner.PetId = 0;
        ClearLocksOn(pet);
        _ships.Remove(pet.Id);
        _events.ShipRemoved(pet);
    }

    /// <summary>
    /// The pet flies into its target and blows up: <see cref="PetCatalog.KamikazeHullFactor"/> times its hull in
    /// damage (credited to its pilot), and it needs repairing before the next launch.
    /// </summary>
    internal void Explode(ShipEntity pet, ShipEntity target, long nowMs)
    {
        var damage = pet.Stats.MaxHull * PetCatalog.KamikazeHullFactor;
        _events.RocketHit(pet.Id, target, damage);
        Kill(pet, null, nowMs);
        if (!target.IsDead) Damage(target, damage, pet, nowMs);
    }

    /// <summary>The collecting pet took one of its pilot's loot boxes: what fits goes into the pet's own hold.</summary>
    internal void CollectForOwner(ShipEntity owner, int lootId)
    {
        var index = _loot.FindIndex(loot => loot.Id == lootId && loot.OwnerId == owner.Id);
        if (index >= 0) TakeLoot(owner, index, intoPet: true);
    }

    /// <summary>The collecting pet took a crystal: what fits goes into the pet's own hold.</summary>
    internal void CollectOreForOwner(ShipEntity owner, ShipEntity pet, int oreId)
    {
        var index = _ores.FindIndex(ore => ore.Id == oreId);
        if (index >= 0) TakeOre(pet, owner, index, intoPet: true);
    }

    /// <summary>
    /// Moves what fits of a loot box into its owner's hold (or, <paramref name="intoPet"/>, its pet's); the box goes
    /// once empty. Returns whether it went (a full ship's hold says so and leaves the box).
    /// </summary>
    private bool TakeLoot(ShipEntity owner, int index, bool intoPet = false)
    {
        var loot = _loot[index];
        if (owner.Hangar is { } hangar)
        {
            var hold = intoPet ? hangar.Pet?.Materials : hangar.Materials;
            var took = 0;
            foreach (var type in loot.Materials.Keys.ToList())
            {
                if (hold is null) break;
                var room = intoPet ? hangar.PetCargoRoom : hangar.CargoRoom;
                var units = Math.Min(loot.Materials[type], room);
                if (units <= 0) continue;
                // The loot skill adds units on top, as far as they fit.
                var bonus = Math.Min(SkillCatalog.Yield(units, hangar.Skills.Level(SkillType.LootYield), Random) - units, room - units);
                hold[type] = hold.GetValueOrDefault(type) + units + bonus;
                if (units == loot.Materials[type]) loot.Materials.Remove(type);
                else loot.Materials[type] -= units;
                took += units + bonus;
            }
            if (took > 0)
            {
                _events.MaterialsChanged(owner);
                Collected(owner, hangar, took);
            }
            if (loot.Materials.Count > 0)
            {
                if (intoPet) return false; // the pet just stops collecting
                if (owner.CollectLootId == loot.Id) owner.CollectLootId = 0;
                _events.CargoFull(owner);
                return false;
            }
        }
        _loot.RemoveAt(index);
        if (owner.CollectLootId == loot.Id) owner.CollectLootId = 0;
        _events.LootGone(owner, loot, collected: true);
        return true;
    }

    /// <summary>A pilot (or its pet) collected units of material: mining progress and quests.</summary>
    private void Collected(ShipEntity owner, HangarState hangar, int units)
    {
        SkillRules.AddProgress(hangar.Skills, SkillTree.Mining, units);
        QuestRules.Progress(hangar.Quests, QuestGoal.CollectMaterials, 0, units);
        _events.ProgressChanged(owner);
    }

    /// <summary>
    /// <paramref name="collector"/> (the pilot's ship or its pet) took a crystal: what fits of its units goes into the
    /// pilot's hold (or, <paramref name="intoPet"/>, the pet's); the rest stays where it was. A full hold takes nothing.
    /// </summary>
    private void TakeOre(ShipEntity collector, ShipEntity owner, int index, bool intoPet = false)
    {
        var ore = _ores[index];
        if (owner.CollectOreId == ore.Id) owner.CollectOreId = 0;
        if (owner.Hangar is { } hangar)
        {
            var hold = intoPet ? hangar.Pet?.Materials : hangar.Materials;
            var room = intoPet ? hangar.PetCargoRoom : hangar.CargoRoom;
            if (hold is null || room <= 0)
            {
                if (!intoPet) _events.CargoFull(owner);
                return;
            }
            var units = Math.Min(ore.Amount, room);
            var bonus = Math.Min(SkillCatalog.Yield(units, hangar.Skills.Level(SkillType.CrystalYield), Random) - units, room - units);
            hold[ore.Type] = hold.GetValueOrDefault(ore.Type) + units + bonus;
            _events.MaterialsChanged(owner);
            Collected(owner, hangar, units + bonus);
            if (units < ore.Amount)
            {
                ore.Amount -= units; // the rest stays for later (or for someone else)
                _events.OreSpawned(ore);
                if (!intoPet) _events.CargoFull(owner);
                return;
            }
        }
        _ores.RemoveAt(index);
        ore.Field.Lying--;
        _events.OreCollected(collector, ore);
    }

    /// <summary>The pilot's loot boxes on the map.</summary>
    internal IEnumerable<Loot> LootOf(ShipEntity owner) => _loot.Where(loot => loot.OwnerId == owner.Id);

    private void ClearLocksOn(ShipEntity ship)
    {
        foreach (var other in _ships.Values)
        {
            if (other.TargetId != ship.Id) continue;
            other.TargetId = 0;
            other.Attacking = false;
            _events.CombatStateChanged(other);
        }
    }

    public ShipEntity SpawnNpc(NpcSpawner spawner, long nowMs)
    {
        var type = spawner.Config.Type;
        var ship = new ShipEntity(_ids.Next(), EntityKind.Npc, type, ShipCatalog.Get(type).Name,
            MoveState.Stationary(spawner.RandomPoint(Random), nowMs))
        {
            Brain = new NpcBrain(spawner),
        };
        _ships.Add(ship.Id, ship);
        _events.ShipSpawned(ship);
        return ship;
    }

    /// <summary>A player leaves the map (disconnect, or a jump to another map).</summary>
    public void RemovePlayerShip(ShipEntity ship)
    {
        RemovePet(ship);
        if (!_ships.Remove(ship.Id)) return;
        _events.ShipRemoved(ship);
    }

    /// <summary>
    /// The player's hangar changed its active ship or equipment: takes over the new values. Another ship comes fully
    /// repaired (it was waiting in the hangar); other equipment keeps the damage taken, within the new maximums. The
    /// other configuration brings back the shield it had when it was left (full if it has not been used yet).
    /// </summary>
    public void ApplyLoadout(ShipEntity ship, long nowMs)
    {
        if (ship.Hangar is not { } hangar) return;
        var newShip = hangar.ActiveShip != ship.Type;
        var shield = ship.Shield;
        if (hangar.ActiveConfig != ship.ShieldConfig && hangar.ActiveConfig is 1 or 2)
        {
            if (ship.ShieldConfig is 1 or 2) ship.ConfigShield[ship.ShieldConfig - 1] = ship.Shield;
            shield = ship.ConfigShield[hangar.ActiveConfig - 1] is >= 0 and var kept ? kept : int.MaxValue;
            ship.ShieldConfig = hangar.ActiveConfig;
        }
        ship.Type = hangar.ActiveShip;
        ship.Stats = LoadoutMath.Compute(hangar);
        ship.Hull = newShip ? ship.Stats.MaxHull : Math.Min(ship.Hull, ship.Stats.MaxHull);
        ship.Shield = newShip ? ship.Stats.MaxShield : Math.Min(shield, ship.Stats.MaxShield);
        if (newShip) ship.ConfigShield[0] = ship.ConfigShield[1] = -1; // the other ship's configurations are full
        var moving = ship.Move.IsMovingAt(nowMs);
        if (moving) // keep going where it was going, at the new speed
            ship.Move = Continued(ship, nowMs);
        _events.ShipChanged(ship);
        if (moving) _events.ShipMoved(ship);
        RefreshPet(ship);
    }

    // ---- Commands ----

    /// <summary>Sends the ship from where it is now toward <paramref name="target"/> (past the map's edges too, as far as it likes).</summary>
    /// <param name="speed">Slower than the ship can fly (a pet keeping pace with its pilot); never faster.</param>
    /// <param name="accel">
    /// With a rate (m/s², the pet) it goes on from <paramref name="startSpeed"/>, speeds up to its pace and slows down
    /// to stop on the target (<see cref="MoveState.Accel"/>); without, it flies at its pace all the way.
    /// </param>
    public void MoveTo(ShipEntity ship, Vector2 target, long nowMs, float? speed = null, float accel = 0f, float startSpeed = 0f)
    {
        if (ship.IsDead || !float.IsFinite(target.X) || !float.IsFinite(target.Y)) return;
        ship.CollectLootId = 0;
        ship.CollectOreId = 0;
        ship.GatherSinceMs = 0;
        var pace = speed is { } slower ? Math.Min(slower, ship.MoveSpeed) : ship.MoveSpeed;
        ship.Move = new MoveState(ship.PositionAt(nowMs), target, pace, nowMs,
            accel > 0f ? startSpeed : 0f, accel);
        _events.ShipMoved(ship);
    }

    /// <summary>Sends the ship right onto one of its loot boxes, to collect it there (others' boxes are ignored).</summary>
    public void CollectLoot(ShipEntity ship, int lootId, long nowMs)
    {
        if (ship.IsDead || _loot.Find(l => l.Id == lootId) is not { } loot || loot.OwnerId != ship.Id) return;
        MoveTo(ship, loot.Position, nowMs);
        ship.CollectLootId = lootId;
        ship.GatherSinceMs = 0;
    }

    /// <summary>
    /// Sends a player's ship right onto an ore crystal, to pick it up there if nobody gets there first (pets and NPCs
    /// do not collect ore).
    /// </summary>
    public void CollectOre(ShipEntity ship, int oreId, long nowMs)
    {
        if (ship.IsDead || !ship.IsPlayer || _ores.Find(o => o.Id == oreId) is not { } ore) return;
        if (ship.Hangar is { CargoRoom: <= 0 })
        {
            _events.CargoFull(ship);
            return;
        }
        MoveTo(ship, ore.Position, nowMs);
        ship.CollectOreId = oreId;
        ship.GatherSinceMs = 0;
    }

    /// <summary>
    /// Locks onto <paramref name="targetId"/> (0 clears). An invalid target (missing, dead, itself) clears the lock.
    /// A new target stops the attack, so a misclick never fires at the wrong ship.
    /// </summary>
    public void SelectTarget(ShipEntity ship, int targetId, long nowMs)
    {
        if (ship.IsDead) return;
        var target = Find(targetId);
        var newTargetId = target is null || target.IsDead || target == ship ? 0 : targetId;
        if (newTargetId != ship.TargetId) ship.Attacking = false;
        ship.TargetId = newTargetId;
        _events.CombatStateChanged(ship);
    }

    /// <summary>
    /// Starts or stops firing at the locked target. Starting without a valid target, or at a player this ship may
    /// not fight here (<see cref="MayAttack"/>), is refused.
    /// </summary>
    public void SetAttacking(ShipEntity ship, bool attacking, long nowMs)
    {
        if (ship.IsDead) return;
        var target = Find(ship.TargetId);
        ship.Attacking = attacking && target is { IsDead: false } && MayAttack(ship, target);
        _events.CombatStateChanged(ship);
    }

    // ---- Simulation ----

    public void Update(long nowMs)
    {
        foreach (var spawner in _spawners)
            spawner.Update(this, nowMs);

        // Copy: ships may die (and NPCs be removed) during the loop.
        _updateBuffer.Clear();
        _updateBuffer.AddRange(_ships.Values);
        foreach (var ship in _updateBuffer)
        {
            if (ship.IsDead)
            {
                if (ship.IsPlayer && nowMs >= ship.RespawnAtMs)
                {
                    if (MapCatalog.RespawnMapFor(ship.Faction, Definition.Id) == Definition.Id) Respawn(ship, nowMs);
                    else _events.RespawnDue(ship);
                }
                continue;
            }
            if (ship.TeleportMapId != 0 && nowMs >= ship.TeleportAtMs)
            {
                var to = ship.TeleportMapId;
                ship.TeleportMapId = 0;
                ship.TeleportAtMs = 0;
                _events.TeleportDue(ship, to);
                continue; // the server moves it off this map
            }
            if (ship.SlowUntilMs != 0 && nowMs >= ship.SlowUntilMs)
            {
                ship.SlowFactor = 1f;
                ship.SlowUntilMs = 0;
                Reroute(ship, nowMs);
                _events.SpeedChanged(ship);
            }
            ship.Brain?.Update(this, ship, nowMs);
            ship.PetBrain?.Update(this, ship, nowMs);
            if (ship.IsDead) continue; // a kamikaze pet is gone
            Fire(ship, nowMs);
            FireRockets(ship, nowMs);
            Regenerate(ship, nowMs);
            HurtInRadiation(ship, nowMs);
        }
        FlyRockets(nowMs);
        UpdateMines(nowMs);
        UpdateLoot(nowMs);
        UpdateOres(nowMs);

        foreach (var ship in _updateBuffer)
        {
            if (!ship.HealthDirty) continue;
            ship.HealthDirty = false;
            if (!ship.IsDead) _events.HealthChanged(ship);
        }
    }

    private void Fire(ShipEntity ship, long nowMs)
    {
        if (!ship.Attacking) return;

        var target = Find(ship.TargetId);
        if (target is null || target.IsDead || !MayAttack(ship, target))
        {
            ship.Attacking = false;
            ship.TargetId = 0;
            _events.CombatStateChanged(ship);
            return;
        }

        if (nowMs < ship.NextFireMs) return;
        var stats = ship.Stats;
        if (stats.LaserDamageMax <= 0) return; // no lasers fitted
        if (Vector2.Distance(ship.PositionAt(nowMs), target.PositionAt(nowMs)) > stats.LaserRange)
            return; // keeps attacking; fires once back in range
        if (IsSheltered(ship, target, nowMs))
            return; // the station's safe zone: keeps attacking, fires once both are out

        ship.NextFireMs = nowMs + stats.FireIntervalMs;
        var multiplier = 1f;
        if (ship.Hangar is { } hangar)
        {
            var before = (hangar.SelectedAmmo, hangar.AmmoCount(hangar.SelectedAmmo));
            var lasers = LoadoutMath.LaserCount(hangar);
            multiplier = HangarRules.ConsumeAmmo(hangar, lasers);
            if ((hangar.SelectedAmmo, hangar.AmmoCount(hangar.SelectedAmmo)) != before)
                _events.AmmoChanged(ship, before.SelectedAmmo);
            if (hangar.SelectedAmmo != before.SelectedAmmo)
                _events.AmmoChanged(ship, hangar.SelectedAmmo); // switched to another in stock: its rounds too
            if (multiplier <= 0f)
            {
                // Out of laser ammunition: stops firing (the target stays locked).
                ship.Attacking = false;
                _events.CombatStateChanged(ship);
                return;
            }
            multiplier *= HangarRules.ConsumeLaserBoost(hangar, lasers, out var used);
            if (used) _events.MaterialsChanged(ship);
        }
        var hitChance = ship.Hangar is { } pilot && ship.IsPlayer
            ? SkillCatalog.HitChance(stats.HitChance, pilot.Skills.Level(SkillType.LaserAccuracy))
            : stats.HitChance;
        var hit = CombatMath.RollHit(Random, hitChance);
        var damage = hit
            ? (int)MathF.Round(CombatMath.RollDamage(Random, stats.LaserDamageMin, stats.LaserDamageMax) * multiplier)
            : 0;
        _events.ShotFired(ship, target, damage, hit);
        if (hit) Damage(target, damage, ship, nowMs);
    }

    /// <summary>Loot boxes on the map (each seen only by its owner).</summary>
    public IReadOnlyList<Loot> LootBoxes => _loot;

    private void DropLoot(ShipEntity npc, ShipEntity owner, long nowMs)
    {
        var drop = MaterialCatalog.RollDrop(npc.Type, Random);
        if (drop.Count == 0) return;
        var loot = new Loot
        {
            Id = _nextLootId++,
            OwnerId = owner.Id,
            Position = npc.PositionAt(nowMs),
            ExpiresMs = nowMs + LootLifetimeMs,
            Materials = drop,
        };
        _loot.Add(loot);
        _events.LootDropped(owner, loot);
    }

    /// <summary>
    /// A box is collected when its owner, sent to it (<see cref="CollectLoot"/>), has stayed on it (within
    /// <see cref="LootPickupRange"/>) for <see cref="MaterialCatalog.LootGatherMs"/>; flying over it does not. Boxes
    /// past their time go.
    /// </summary>
    private void UpdateLoot(long nowMs)
    {
        for (var i = _loot.Count - 1; i >= 0; i--)
        {
            var loot = _loot[i];
            var owner = Find(loot.OwnerId);
            if (owner is { IsDead: false } && owner.CollectLootId == loot.Id && Vector2.Distance(owner.PositionAt(nowMs), loot.Position) <= LootPickupRange)
            {
                if (owner.GatherSinceMs == 0) owner.GatherSinceMs = nowMs;
                if (nowMs - owner.GatherSinceMs < MaterialCatalog.LootGatherMs) continue;
                owner.GatherSinceMs = 0;
                TakeLoot(owner, i);
            }
            else if (nowMs >= loot.ExpiresMs || owner is null)
            {
                _loot.RemoveAt(i);
                _events.LootGone(owner, loot, collected: false);
            }
        }
    }

    /// <summary>Ore crystals lying on the map (everyone on it sees them).</summary>
    public IReadOnlyList<Ore> Ores => _ores;

    /// <summary>
    /// Fields grow their crystals (all at once the first time, then one every <see cref="OreFieldConfig.GrowMs"/>);
    /// a player's ship sent to a crystal (<see cref="CollectOre"/>) picks it up once it has stayed on it for the
    /// crystal's <see cref="MaterialCatalog.GatherMs"/>; flying over it does not, and the first to finish gets it.
    /// </summary>
    private void UpdateOres(long nowMs)
    {
        foreach (var field in _oreFields)
        {
            if (field.NextGrowMs < 0)
            {
                while (field.Lying < field.Config.Count) GrowOre(field);
                field.NextGrowMs = nowMs + field.Config.GrowMs;
            }
            else if (field.Lying >= field.Config.Count) field.NextGrowMs = nowMs + field.Config.GrowMs;
            else if (nowMs >= field.NextGrowMs)
            {
                GrowOre(field);
                field.NextGrowMs = nowMs + field.Config.GrowMs;
            }
        }
        if (_ores.Count == 0) return;
        foreach (var ship in _ships.Values)
        {
            if (ship.CollectOreId == 0 || ship.IsDead) continue;
            var index = _ores.FindIndex(ore => ore.Id == ship.CollectOreId);
            if (index < 0)
            {
                ship.CollectOreId = 0; // someone else got it
                ship.GatherSinceMs = 0;
                continue;
            }
            if (Vector2.Distance(ship.PositionAt(nowMs), _ores[index].Position) > LootPickupRange) continue;
            if (ship.GatherSinceMs == 0) ship.GatherSinceMs = nowMs;
            if (nowMs - ship.GatherSinceMs < MaterialCatalog.GatherMs(_ores[index].Amount)) continue;
            ship.GatherSinceMs = 0;
            TakeOre(ship, ship, index);
        }
    }

    private void GrowOre(OreField field)
    {
        var type = field.Config.Crystals is { Count: > 0 } crystals ? MaterialCatalog.RollCrystal(Random, crystals) : MaterialCatalog.RollCrystal(Random);
        var ore = new Ore
        {
            Id = _nextOreId++, Type = type, Amount = MaterialCatalog.RollOreAmount(type, Random),
            Position = field.RandomPoint(Random), Field = field,
        };
        _ores.Add(ore);
        field.Lying++;
        _events.OreSpawned(ore);
    }

    private bool IsSheltered(ShipEntity ship, ShipEntity target, long nowMs) =>
        IsInSafeZone(ship, nowMs) || (target.IsPlayerSide && IsInSafeZone(target, nowMs));

    /// <summary>
    /// The pilot launches rockets at its locked target, handled in the next tick: with
    /// <see cref="LaunchRocketsPacket.RocketLauncher"/> (Space, a rocket slot) the rocket launcher fires if it has
    /// reloaded; with <see cref="LaunchRocketsPacket.MultiLauncher"/> (a salvo rocket slot) the multi rocket launcher
    /// fires the rockets it has loaded, however many.
    /// </summary>
    public void LaunchRockets(ShipEntity ship, byte launcher = LaunchRocketsPacket.RocketLauncher)
    {
        if (ship.IsDead || ship.Hangar is null) return;
        if (launcher == LaunchRocketsPacket.MultiLauncher) ship.SalvoRequested = true;
        else ship.RocketsRequested = true;
    }

    /// <summary>
    /// A player's rocket launchers (<see cref="LoadoutMath.Launchers"/>): the rocket launcher fires the selected rockets
    /// (<see cref="HangarState.SelectedRocket"/>), the multi rocket launcher its own (<see cref="HangarState.SelectedSalvo"/>).
    /// The multi rocket launcher loads one rocket every reload time whether or not the ship fights (as many as there
    /// are rockets). At a target in <see cref="CombatMath.RocketRange"/>, while the ship attacks it, the rocket launcher
    /// fires one rocket every reload time and the full multi rocket launcher fires its salvo, each unless the pilot
    /// turned its automation off (<see cref="HangarState.AutoRockets"/>, <see cref="HangarState.AutoSalvo"/>); when
    /// the pilot launches (<see cref="LaunchRockets"/>) the chosen one fires. Without rockets they wait. Their state
    /// goes to the pilot when it changes (<see cref="IMapEvents.LaunchersChanged"/>).
    /// </summary>
    private void FireRockets(ShipEntity ship, long nowMs)
    {
        var askedRocket = ship.RocketsRequested;
        var askedSalvo = ship.SalvoRequested;
        ship.RocketsRequested = ship.SalvoRequested = false;
        if (ship.Hangar is not { } hangar) return;
        OwnedItem? single = null, multi = null;
        foreach (var item in LoadoutMath.Launchers(hangar))
        {
            if (ItemCatalog.Get(item.Type).Category == ItemCategory.MultiLauncher) multi ??= item;
            else single ??= item;
        }
        if (single is not null && hangar.PickRocketInStock()) _events.AmmoChanged(ship, hangar.SelectedRocket);
        if (multi is not null && hangar.PickSalvoInStock()) _events.AmmoChanged(ship, hangar.SelectedSalvo);
        // Other rockets chosen (or picked when the old ones ran out): the launcher loads again from the start.
        if (single is not null)
        {
            if (ship.LoadedRocket is { } was && was != hangar.SelectedRocket)
                ship.NextRocketMs = nowMs + ItemCatalog.Get(single.Type).ReloadMs;
            ship.LoadedRocket = hangar.SelectedRocket;
        }
        if (multi is not null && hangar.SalvoLoadedType != hangar.SelectedSalvo)
        {
            if (hangar.SalvoLoadedType is not null)
            {
                ship.RocketsLoaded = 0;
                ship.NextLoadMs = nowMs + ItemCatalog.Get(multi.Type).ReloadMs;
            }
            hangar.SalvoLoadedType = hangar.SelectedSalvo;
        }
        var rockets = hangar.AmmoCount(hangar.SelectedRocket);
        var salvo = multi is null ? null : ItemCatalog.Get(multi.Type);
        LoadSalvo(ship, salvo, hangar.AmmoCount(hangar.SelectedSalvo), nowMs);

        var autoSingle = ship.Attacking && hangar.AutoRockets;
        var autoMulti = ship.Attacking && hangar.AutoSalvo;
        var fireSingle = single is not null && (askedRocket || autoSingle) && nowMs >= ship.NextRocketMs && rockets > 0;
        var fireMulti = salvo is not null && ship.RocketsLoaded > 0
                        && (askedSalvo || (autoMulti && ship.RocketsLoaded >= salvo.Salvo));
        if ((fireSingle || fireMulti) && Find(ship.TargetId) is { IsDead: false } target && MayAttack(ship, target)
            && Vector2.Distance(ship.PositionAt(nowMs), target.PositionAt(nowMs)) <= CombatMath.RocketRange
            && !IsSheltered(ship, target, nowMs)) // without a valid target Fire() clears the lock
        {
            if (fireSingle)
            {
                ship.NextRocketMs = nowMs + ItemCatalog.Get(single!.Type).ReloadMs;
                Launch(ship, target, single, 1, hangar.SelectedRocket, nowMs);
            }
            if (fireMulti)
            {
                var count = ship.RocketsLoaded;
                ship.RocketsLoaded = 0;
                ship.NextLoadMs = nowMs + salvo!.ReloadMs;
                Launch(ship, target, multi!, count, hangar.SelectedSalvo, nowMs);
            }
        }
        ReportLaunchers(ship, single, salvo, LoadoutMath.MineLayer(hangar), LoadoutMath.Extra(hangar, ItemType.Teleporter));
    }

    /// <summary>
    /// The multi rocket launcher loads one rocket every reload time while it is not full and there are rockets to
    /// load (<see cref="ShipEntity.NextLoadMs"/> 0: not loading; the first one then comes at once).
    /// </summary>
    private static void LoadSalvo(ShipEntity ship, ItemStats? launcher, int stock, long nowMs)
    {
        if (launcher is null)
        {
            ship.RocketsLoaded = 0;
            ship.NextLoadMs = 0;
            return;
        }
        ship.RocketsLoaded = Math.Min(ship.RocketsLoaded, launcher.Salvo); // a smaller launcher since
        if (ship.RocketsLoaded >= launcher.Salvo || stock <= ship.RocketsLoaded)
        {
            ship.NextLoadMs = 0;
            return;
        }
        if (nowMs >= ship.NextLoadMs)
        {
            ship.RocketsLoaded++;
            ship.NextLoadMs = ship.RocketsLoaded < launcher.Salvo && stock > ship.RocketsLoaded ? nowMs + launcher.ReloadMs : 0;
        }
    }

    /// <summary>Tells the pilot about its launchers and mine layer when anything about them changed.</summary>
    private void ReportLaunchers(ShipEntity ship, OwnedItem? single, ItemStats? salvo, OwnedItem? mineLayer,
        OwnedItem? teleporter)
    {
        var state = new LauncherPacket(
            single is null ? 0 : ship.NextRocketMs, single is null ? 0 : ItemCatalog.Get(single.Type).ReloadMs,
            (byte)ship.RocketsLoaded, (byte)(salvo?.Salvo ?? 0), ship.NextLoadMs, salvo?.ReloadMs ?? 0,
            mineLayer is null ? 0 : ship.NextMineMs, mineLayer is null ? 0 : ItemCatalog.Get(mineLayer.Type).ReloadMs,
            teleporter is null ? 0 : ship.NextTeleportMs, teleporter is null ? 0 : ItemCatalog.Get(teleporter.Type).ReloadMs,
            ship.TeleportMapId != 0 ? Math.Max(1, ship.TeleportAtMs) : 0);
        if (state == ship.LauncherState) return;
        ship.LauncherState = state;
        _events.LaunchersChanged(ship);
    }

    private void Launch(ShipEntity ship, ShipEntity target, OwnedItem launcher, int count, AmmoType type, long nowMs)
    {
        var hangar = ship.Hangar!;
        count = HangarRules.Take(hangar, type, count);
        if (count == 0) return;
        if (AmmoCatalog.IsSalvo(type)) hangar.PickSalvoInStock(); // the next shots take another kind if this one ran out
        else hangar.PickRocketInStock();
        _events.AmmoChanged(ship, type);
        var damage = AmmoCatalog.Get(type).Damage * LoadoutMath.LevelFactor(launcher.Level);
        var from = ship.PositionAt(nowMs);
        var aim = target.PositionAt(nowMs);
        var seed = (ushort)Random.Next(ushort.MaxValue + 1);
        var pyroxUsed = false;
        var hitChance = SkillCatalog.HitChance(SkillCatalog.RocketHitChance, hangar.Skills.Level(SkillType.RocketAccuracy));
        for (var i = 0; i < count; i++)
        {
            var boost = HangarRules.ConsumeRocketBoost(hangar);
            pyroxUsed |= boost > 1f;
            _rockets.Add(new Rocket
            {
                AttackerId = ship.Id,
                TargetId = target.Id,
                Damage = (int)MathF.Round(damage * boost),
                ExpiresMs = nowMs + CombatMath.RocketLifetimeMs,
                LaunchedMs = nowMs,
                HitChance = hitChance,
                Position = from,
                Heading = RocketFlight.LaunchHeading(from, aim, RocketFlight.LaunchAngle(seed, i, count)),
            });
        }
        if (pyroxUsed) _events.MaterialsChanged(ship);
        ship.LastRocketTargetId = target.Id;
        ship.LastRocketMs = nowMs;
        _events.RocketsFired(ship, target, count, seed);
    }

    // ---- Mines ----

    /// <summary>A mine is armed this long after it was laid.</summary>
    public const int MineArmMs = 5000;
    /// <summary>An unused mine goes away after this long.</summary>
    public const int MineLifetimeMs = 180_000;
    /// <summary>A ship this close to an armed mine sets it off.</summary>
    public const float MineTriggerRadius = 8f;

    /// <summary>Mines on the map.</summary>
    public IReadOnlyList<Mine> Mines => _mines;

    /// <summary>
    /// Lays a mine of <paramref name="type"/> where the ship is, with the mine layer of its configuration in use, once
    /// it has reloaded (<see cref="ItemStats.ReloadMs"/>); not in the station's safe zone. Uses one of its rounds.
    /// </summary>
    public HangarError LayMine(ShipEntity ship, AmmoType type, long nowMs)
    {
        if (ship.Hangar is not { } hangar) return HangarError.NotOwned;
        if (ship.IsDead) return HangarError.ShipDestroyed;
        if (!AmmoCatalog.IsMine(type)) return HangarError.UnknownAmmo;
        if (LoadoutMath.MineLayer(hangar) is not { } layer) return HangarError.NoMineLayer;
        if (nowMs < ship.NextMineMs) return HangarError.NotReady;
        if (IsInSafeZone(ship, nowMs)) return HangarError.InSafeZone;
        if (HangarRules.Take(hangar, type, 1) == 0) return HangarError.NoRounds;
        ship.NextMineMs = nowMs + ItemCatalog.Get(layer.Type).ReloadMs;
        var mine = new Mine
        {
            Id = _ids.Next(),
            OwnerId = ship.Id,
            Type = type,
            Position = ship.PositionAt(nowMs),
            ArmedAtMs = nowMs + MineArmMs,
            ExpiresMs = nowMs + MineLifetimeMs,
            Damage = (int)MathF.Round(AmmoCatalog.Get(type).Damage * LoadoutMath.LevelFactor(layer.Level)),
        };
        _mines.Add(mine);
        _events.MineLaid(ship, mine);
        _events.AmmoChanged(ship, type);
        return HangarError.None;
    }

    // ---- Extras ----

    /// <summary>
    /// Uses the extra of <paramref name="type"/> fitted to the ship. The teleporter sets the ship off to
    /// <paramref name="mapId"/> <see cref="HangarRules.TeleportDelayMs"/> later (<see cref="IMapEvents.TeleportDue"/>;
    /// dying meanwhile cancels it) and is ready again after its reload time.
    /// </summary>
    public HangarError UseExtra(ShipEntity ship, ItemType type, int mapId, long nowMs)
    {
        if (ship.Hangar is not { } hangar) return HangarError.NotOwned;
        if (ship.IsDead) return HangarError.ShipDestroyed;
        if (LoadoutMath.Extra(hangar, type) is not { } extra) return HangarError.NoExtra;
        if (type != ItemType.Teleporter) return HangarError.UnknownItem;
        if (MapCatalog.Find(mapId) is not { } destination) return HangarError.NoSuchMap;
        if (mapId == Definition.Id) return HangarError.SameMap;
        if (destination.Pirate || Definition.Pirate) return HangarError.NoTeleport; // only the gates lead in and out
        if (ship.TeleportMapId != 0 || nowMs < ship.NextTeleportMs) return HangarError.NotReady;
        ship.TeleportMapId = mapId;
        ship.TeleportAtMs = nowMs + HangarRules.TeleportDelayMs;
        ship.NextTeleportMs = nowMs + ItemCatalog.Get(extra.Type).ReloadMs;
        return HangarError.None;
    }

    /// <summary>
    /// Armed mines go off under the first ship that passes over them, whoever it is (their owner and pets too, not
    /// a player in the safe zone); mines that lay too long go away. A mine stays when its owner leaves the map (or
    /// logs out): it then goes off with nobody as the attacker.
    /// </summary>
    private void UpdateMines(long nowMs)
    {
        for (var i = _mines.Count - 1; i >= 0; i--)
        {
            var mine = _mines[i];
            if (nowMs >= mine.ExpiresMs)
            {
                _mines.RemoveAt(i);
                _events.MineGone(mine, exploded: false);
                continue;
            }
            if (nowMs < mine.ArmedAtMs) continue;
            if (!_ships.Values.Any(ship => Affects(mine, ship, MineTriggerRadius, nowMs))) continue;
            _mines.RemoveAt(i);
            _events.MineGone(mine, exploded: true);
            Explode(mine, Find(mine.OwnerId), nowMs);
        }
    }

    /// <param name="owner">Null when the owner is no longer on the map.</param>
    private void Explode(Mine mine, ShipEntity? owner, long nowMs)
    {
        var stats = AmmoCatalog.Get(mine.Type);
        var hit = _ships.Values.Where(ship => Affects(mine, ship, stats.Radius, nowMs)).ToList();
        foreach (var ship in hit)
        {
            if (mine.Damage > 0)
            {
                // The owner is the attacker only of those it may fight: its own ship, its pet and its friends are
                // just caught in the blast (nobody fights back against them).
                var attacker = owner is not null && ship != owner && ship.OwnerId != owner.Id && MayAttack(owner, ship)
                    ? owner : null;
                _events.RocketHit(mine.OwnerId, ship, mine.Damage);
                Damage(ship, mine.Damage, attacker, nowMs);
            }
            if (stats.SlowPercent > 0 && !ship.IsDead) Slow(ship, stats.SlowPercent, stats.EffectMs, nowMs);
        }
    }

    /// <summary>Whether a mine's blast reaches <paramref name="ship"/>: anyone within the distance, not in the safe zone.</summary>
    private bool Affects(Mine mine, ShipEntity ship, float distance, long nowMs) =>
        !ship.IsDead && !(ship.IsPlayerSide && IsInSafeZone(ship, nowMs))
        && Vector2.Distance(ship.PositionAt(nowMs), mine.Position) <= distance;

    /// <summary>Slows the ship to <c>100 - percent</c>% of its speed for <paramref name="durationMs"/>.</summary>
    private void Slow(ShipEntity ship, int percent, int durationMs, long nowMs)
    {
        ship.SlowFactor = Math.Clamp(1f - percent / 100f, 0.1f, 1f);
        ship.SlowUntilMs = nowMs + durationMs;
        Reroute(ship, nowMs);
        _events.SpeedChanged(ship);
    }

    /// <summary>
    /// The ship's course from here on to where it was going, at the speed it may fly now (the pet's smooth start and
    /// stop kept, from the speed it has).
    /// </summary>
    private static MoveState Continued(ShipEntity ship, long nowMs)
    {
        var move = ship.Move;
        return new MoveState(ship.PositionAt(nowMs), move.To, ship.MoveSpeed, nowMs,
            move.Accel > 0f ? move.SpeedAt(nowMs) : 0f, move.Accel);
    }

    /// <summary>A moving ship keeps going where it was going, at the speed it has now.</summary>
    private void Reroute(ShipEntity ship, long nowMs)
    {
        if (!ship.Move.IsMovingAt(nowMs)) return;
        ship.Move = Continued(ship, nowMs);
        _events.ShipMoved(ship);
    }

    /// <summary>Flies every rocket on, turning towards where its target is now; one that reaches it hits.</summary>
    private void FlyRockets(long nowMs)
    {
        var seconds = _lastRocketStepMs < 0 ? 0f : (nowMs - _lastRocketStepMs) / 1000f;
        _lastRocketStepMs = nowMs;
        for (var i = _rockets.Count - 1; i >= 0; i--)
        {
            var rocket = _rockets[i];
            var target = Find(rocket.TargetId);
            if (target is null || target.IsDead || nowMs >= rocket.ExpiresMs)
            {
                _rockets.RemoveAt(i);
                continue;
            }
            var aim = target.PositionAt(nowMs);
            var distance = Vector2.Distance(aim, rocket.Position);
            var step = CombatMath.RocketSpeed * seconds;
            if (distance > step + CombatMath.RocketHitDistance)
            {
                (rocket.Position, rocket.Heading) = RocketFlight.Step(rocket.Position, rocket.Heading, aim,
                    (nowMs - rocket.LaunchedMs) / 1000f, seconds);
                continue;
            }
            _rockets.RemoveAt(i);
            if (target.IsPlayerSide && IsInSafeZone(target, nowMs)) continue; // it reached the station: no harm
            if (!CombatMath.RollHit(Random, rocket.HitChance))
            {
                _events.RocketHit(rocket.AttackerId, target, 0); // a miss
                continue;
            }
            _events.RocketHit(rocket.AttackerId, target, rocket.Damage);
            Damage(target, rocket.Damage, Find(rocket.AttackerId), nowMs);
        }
    }

    internal void Damage(ShipEntity target, int damage, ShipEntity? attacker, long nowMs)
    {
        var result = CombatMath.Apply(target.Hull, target.Shield, damage, target.Stats.ShieldAbsorb);
        target.Hull = result.Hull;
        target.Shield = result.Shield;
        target.LastDamagedMs = nowMs;
        target.HealthDirty = true;
        if (attacker is not null)
        {
            target.LastAttackerId = attacker.Id;
            target.LastAttackedMs = nowMs;
        }

        if (target.Hull <= 0)
        {
            Kill(target, attacker, nowMs);
            return;
        }
        if (attacker is not null) target.Brain?.OnDamaged(this, target, attacker, nowMs);
    }

    private void Kill(ShipEntity ship, ShipEntity? killer, long nowMs)
    {
        ship.IsDead = true;
        ship.Attacking = false;
        ship.RocketsLoaded = 0;
        ship.NextLoadMs = 0;
        var wasSlow = ship.SlowUntilMs != 0;
        ship.SlowFactor = 1f;
        ship.SlowUntilMs = 0;
        if (wasSlow) _events.SpeedChanged(ship);
        ship.TeleportAtMs = 0; // a teleport under way is lost
        ship.TeleportMapId = 0;
        ship.TargetId = 0;
        ship.CollectOreId = 0;
        ship.GatherSinceMs = 0;
        ship.HealthDirty = false;
        ship.Move = MoveState.Stationary(ship.PositionAt(nowMs), nowMs);
        _events.ShipDied(ship, killer);

        // Everyone locked onto it loses the target now, not at their next shot.
        ClearLocksOn(ship);

        // A pet's kills are its pilot's.
        var rewarded = killer is { IsPet: true } ? Find(killer.OwnerId) : killer;
        if (rewarded is { IsPlayer: true } && ship.Kind == EntityKind.Npc)
        {
            var eter = Definition.Tier >= 5 ? ship.Stats.EterReward : 0;
            _events.Rewarded(rewarded, ship.Stats.XpReward, ship.Stats.CreditReward, eter);
            DropLoot(ship, rewarded, nowMs);
            if (rewarded.Hangar is { } pilot)
            {
                SkillRules.AddProgress(pilot.Skills, SkillTree.Combat, SkillRules.CombatWorth(ship.Type));
                QuestRules.OnKill(pilot.Quests, ship.Type);
                _events.ProgressChanged(rewarded);
            }
        }

        if (ship.IsPet)
        {
            _ships.Remove(ship.Id);
            if (Find(ship.OwnerId) is { } owner)
            {
                owner.PetId = 0;
                if (owner.Hangar?.Pet is { } pet) pet.Out = false;
                _events.PetLost(owner);
            }
        }
        else if (ship.IsPlayer)
        {
            RemovePet(ship);
            ship.RespawnAtMs = nowMs + WorldConfig.PlayerRespawnDelayMs;
            _events.CombatStateChanged(ship);
        }
        else
        {
            _ships.Remove(ship.Id);
            ship.Brain?.Home.OnNpcDied(nowMs);
        }
    }

    /// <summary>Brings a destroyed player back, fully repaired, near the spawn center (the station if there is one).</summary>
    public void Respawn(ShipEntity ship, long nowMs)
    {
        if (!ship.IsDead || !_ships.ContainsKey(ship.Id)) return;
        ship.IsDead = false;
        ship.Hull = ship.Stats.MaxHull;
        ship.Shield = ship.Stats.MaxShield;
        ship.ConfigShield[0] = ship.ConfigShield[1] = -1;
        ship.Move = MoveState.Stationary(RandomSpawnPoint(), nowMs);
        ship.LastDamagedMs = long.MinValue / 2;
        _events.ShipSpawned(ship);
        if (ship.Hangar?.Pet is { Out: true } && ship.PetId == 0) SpawnPet(ship, nowMs);
    }

    /// <summary>Out of combat, shield and then hull fill up again in one-second steps.</summary>
    /// <summary>
    /// The radiation zone, past the map's edges: a player or a pet there takes <see cref="WorldConfig.RadiationDamageShare"/> of its hull every
    /// <see cref="WorldConfig.RadiationDamageEveryMs"/> (straight to the hull, the shield does not stop it; the first
    /// <see cref="WorldConfig.RadiationGraceMs"/> after going in). Creatures are not hurt.
    /// </summary>
    private void HurtInRadiation(ShipEntity ship, long nowMs)
    {
        if (!ship.IsPlayerSide || WorldConfig.IsOnMap(ship.PositionAt(nowMs)))
        {
            ship.RadiationDamageAtMs = 0;
            return;
        }
        if (ship.RadiationDamageAtMs == 0) ship.RadiationDamageAtMs = nowMs + WorldConfig.RadiationGraceMs;
        if (nowMs < ship.RadiationDamageAtMs) return;
        ship.RadiationDamageAtMs = nowMs + WorldConfig.RadiationDamageEveryMs;
        var damage = Math.Max(1, (int)(ship.Stats.MaxHull * WorldConfig.RadiationDamageShare));
        _events.RocketHit(0, ship, damage); // the number over the ship (nobody attacked it)
        ship.Hull -= damage;
        ship.LastDamagedMs = nowMs;
        ship.HealthDirty = true;
        if (ship.Hull <= 0)
        {
            ship.Hull = 0;
            Kill(ship, null, nowMs);
        }
    }

    private static void Regenerate(ShipEntity ship, long nowMs)
    {
        if (nowMs < ship.NextRegenMs) return;
        ship.NextRegenMs = nowMs + RegenStepMs;

        var stats = ship.Stats;
        var sinceDamage = nowMs - ship.LastDamagedMs;
        if (sinceDamage >= CombatMath.ShieldRegenDelayMs && ship.Shield < stats.MaxShield)
        {
            ship.Shield = Math.Min(stats.MaxShield,
                ship.Shield + CombatMath.RegenAmount(stats.MaxShield, CombatMath.ShieldRegenPerSecond));
            ship.HealthDirty = true;
        }
        if (sinceDamage >= CombatMath.HullRegenDelayMs && ship.Hull < stats.MaxHull)
        {
            ship.Hull = Math.Min(stats.MaxHull,
                ship.Hull + CombatMath.RegenAmount(stats.MaxHull, CombatMath.HullRegenPerSecond));
            ship.HealthDirty = true;
        }
    }

    private Vector2 RandomSpawnPoint() => WorldConfig.RandomSpawnPoint(Random);
}
