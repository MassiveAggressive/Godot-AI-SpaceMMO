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
    /// <summary>Skill XP earned is told to its pilot this often (ms) at most.</summary>
    public const int ProgressEveryMs = 1000;

    private readonly Dictionary<int, ShipEntity> _ships = new();
    private readonly List<NpcSpawner> _spawners;
    private readonly IMapEvents _events;
    private readonly List<ShipEntity> _updateBuffer = new();
    private readonly List<Rocket> _rockets = new();
    private readonly List<Loot> _loot = new();
    private int _nextLootId = 1;
    private readonly List<Ore> _ores = new();
    private readonly List<OreField> _oreFields;
    private int _nextOreId = 1;
    private readonly RichOre? _richOre;
    /// <summary>The rich field lying now (if any), until when, and when the next one turns up (-1: not set yet).</summary>
    private OreField? _richField;
    private long _richUntilMs;
    private long _nextRichMs = -1;

    /// <summary>How close the owner must fly to a loot box to collect it.</summary>
    public const float LootPickupRange = 1.5f;
    /// <summary>How long a loot box waits for its owner.</summary>
    public const int LootLifetimeMs = 60_000;
    private long _lastRocketStepMs = -1;
    private readonly EntityIdSource _ids;
    private readonly SkillXp _skillXp;

    /// <param name="definition">The map (default: <see cref="MapCatalog.Default"/>).</param>
    /// <param name="ids">Entity ids, shared by all maps of a server (default: this map's own).</param>
    /// <param name="oreFields">Where ore crystals grow (none by default).</param>
    /// <param name="richOre">Rich fields that turn up at random (none by default).</param>
    public Map(IMapEvents events, Random? random = null, IEnumerable<SpawnerConfig>? spawners = null,
        MapDefinition? definition = null, EntityIdSource? ids = null, IEnumerable<OreFieldConfig>? oreFields = null,
        RichOre? richOre = null)
    {
        _events = events;
        _skillXp = new SkillXp(this);
        Random = random ?? new Random();
        Definition = definition ?? MapCatalog.Default;
        _oreFields = (oreFields ?? []).Select(config => new OreField(config, Definition)).ToList();
        _richOre = richOre;
        _spawners = (spawners ?? []).Select(config => new NpcSpawner(config, Definition)).ToList();
        _ids = ids ?? new EntityIdSource();
    }

    public MapDefinition Definition { get; }
    public Random Random { get; }

    /// <summary>Skill XP is multiplied by this (more than 1 only on test servers).</summary>
    public double XpFactor { get; init; } = 1;

    /// <summary>A pilot's rocket's chance to hit (tests make it sure).</summary>
    public float RocketHitChance { get; init; } = CombatMath.RocketHitChance;

    /// <summary>Whether the station (<see cref="MapDefinition.StationPosition"/>) is a safe zone. Off in most tests.</summary>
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
            MoveState.Stationary(position is { } at ? Definition.Clamp(at) : RandomSpawnPoint(), nowMs),
            LoadoutMath.Compute(hangar))
        {
            Hangar = hangar,
            Faction = faction,
            ClanTag = clanTag,
            ArrivedMs = nowMs,
        };
        if (health is var (hull, shield))
        {
            ship.Hull = Math.Clamp(hull, 1, ship.Stats.MaxHull);
            ship.Shield = Math.Clamp(shield, 0, ship.Stats.MaxShield);
        }
        _ships.Add(ship.Id, ship);
        _events.ShipSpawned(ship);
        if (hangar is { Pet.Out: true, CanUsePet: true }) SpawnPet(ship, nowMs);
        return ship;
    }

    /// <summary>
    /// How long (ms) until <paramref name="ship"/> may use a gate: <see cref="WorldConfig.GateCooldownMs"/> after it
    /// came onto this map (less with the pilot's navigation skill), so a jump is not followed at once by another one back
    /// (0: now).
    /// </summary>
    public static long GateReadyInMs(ShipEntity ship, long nowMs) =>
        Math.Max(0, ship.ArrivedMs + (long)(WorldConfig.GateCooldownMs * (1f - BonusOf(ship, BonusKind.GateWait))) - nowMs);

    /// <summary>The bonus of the skills of the ship's pilot (0 for NPCs and pets).</summary>
    private static float BonusOf(ShipEntity ship, BonusKind kind) =>
        ship.Hangar is { } hangar ? SkillBonuses.Total(hangar.Skills, kind, hangar.ActiveShip) : 0f;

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
        if (!owner.Hangar.CanUsePet) return HangarError.SkillTooLow;
        pet.Out = true;
        if (owner.PetId == 0) SpawnPet(owner, nowMs);
        return HangarError.None;
    }

    /// <summary>Takes over the pet's values after its pilot's hangar or ship changed (hull and shield kept within them).</summary>
    public void RefreshPet(ShipEntity owner)
    {
        if (PetOf(owner) is not { } pet || owner.Hangar is not { } hangar) return;
        if (!hangar.CanUsePet)
        {
            if (hangar.Pet is { } owned) owned.Out = false;
            RemovePet(owner); // the pet's line was closed (test servers)
            return;
        }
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
            MoveState.Stationary(Definition.Clamp(from + PetBrain.FollowOffset(owner, nowMs)), nowMs),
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
        if (!target.IsDead) Damage(target, damage, pet, nowMs, DamageSource.Kamikaze);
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
                hold[type] = hold.GetValueOrDefault(type) + units;
                if (units == loot.Materials[type]) loot.Materials.Remove(type);
                else loot.Materials[type] -= units;
                took += units;
            }
            if (took > 0)
            {
                _events.MaterialsChanged(owner);
                Collected(owner, hangar, took, loot: true, intoPet);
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

    /// <summary>A pilot (or its pet) collected units of material, from a creature's box or a crystal: skills and quests.</summary>
    private void Collected(ShipEntity owner, HangarState hangar, int units, bool loot, bool byPet)
    {
        _skillXp.Collected(owner, units, loot, byPet);
        if (QuestRules.Progress(hangar.Quests, QuestGoal.CollectMaterials, 0, units)) QuestMoved(owner);
    }

    /// <summary>A quest moved on: its pilot is told at the end of the tick.</summary>
    private static void QuestMoved(ShipEntity ship)
    {
        ship.ProgressDirty = true;
        ship.NextProgressMs = 0;
    }

    /// <summary>The player jumps through a gate of this map (it leaves right after).</summary>
    public void Jumped(ShipEntity ship, int gateId, long nowMs)
    {
        _skillXp.Jumped(ship, gateId, nowMs);
        ReportProgress(ship, nowMs); // now: this ship has no next tick here
    }

    /// <summary>
    /// Tells a pilot that its skills or quests moved on, once a second at most, but at once when a skill rose or a quest
    /// moved. A skill that rose may make more of the ship work (items, drones).
    /// </summary>
    internal void ReportProgress(ShipEntity ship, long nowMs)
    {
        if (!ship.ProgressDirty || (ship.RaisedSkills.Count == 0 && ship.RaisedModels.Count == 0 && nowMs < ship.NextProgressMs)) return;
        ship.ProgressDirty = false;
        ship.NextProgressMs = nowMs + ProgressEveryMs;
        var raised = ship.RaisedSkills.ToList();
        ship.RaisedSkills.Clear();
        var mastered = ship.RaisedModels.ToList();
        ship.RaisedModels.Clear();
        if (raised.Count + mastered.Count > 0 && ship.Hangar is { } hangar)
        {
            QuestRules.CheckSkills(hangar);
            ApplyLoadout(ship, nowMs);
        }
        _events.ProgressChanged(ship, raised, mastered);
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
            hold[ore.Type] = hold.GetValueOrDefault(ore.Type) + units;
            _events.MaterialsChanged(owner);
            Collected(owner, hangar, units, loot: false, intoPet);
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
    /// repaired (it was waiting in the hangar); other equipment keeps the damage taken, within the new maximums.
    /// </summary>
    public void ApplyLoadout(ShipEntity ship, long nowMs)
    {
        if (ship.Hangar is not { } hangar) return;
        var newShip = hangar.ActiveShip != ship.Type;
        ship.Type = hangar.ActiveShip;
        ship.Stats = LoadoutMath.Compute(hangar);
        ship.Launchers = null;
        ship.Hull = newShip ? ship.Stats.MaxHull : Math.Min(ship.Hull, ship.Stats.MaxHull);
        ship.Shield = newShip ? ship.Stats.MaxShield : Math.Min(ship.Shield, ship.Stats.MaxShield);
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
        var pace = speed is { } slower ? Math.Min(slower, ship.Stats.Speed) : ship.Stats.Speed;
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
        if (ore.Rock)
        {
            Mine(ship, ore, nowMs);
            return;
        }
        MoveTo(ship, ore.Position, nowMs);
        ship.CollectOreId = oreId;
        ship.GatherSinceMs = 0;
    }

    /// <summary>
    /// Sets the ship's mining tools on an asteroid: it flies into <see cref="MiningMath.Range"/> if it is farther and
    /// mines from there (<see cref="UpdateMining"/>) until it leaves the range, its hold is full or the asteroid gone.
    /// It may move and fight meanwhile.
    /// </summary>
    private void Mine(ShipEntity ship, Ore ore, long nowMs)
    {
        if (ship.Hangar is not { } hangar || !MiningMath.Tools(hangar).Any())
        {
            _events.NoMiningTool(ship);
            return;
        }
        var at = ship.PositionAt(nowMs);
        if (MiningMath.StandPoint(at, ship.Move.IsMovingAt(nowMs) ? ship.Move.To : at, ore.Position) is { } stand)
            MoveTo(ship, stand, nowMs);
        if (ship.MineOreId == ore.Id) return; // asked again: the cycle goes on
        StopMining(ship);
        ship.MineOreId = ore.Id;
    }

    private void StopMining(ShipEntity ship)
    {
        var worked = ship.MineCycleEndMs != 0;
        ship.MineOreId = 0;
        ship.MineCycleEndMs = 0;
        if (worked) _events.Mining(ship, null, 0);
    }

    /// <summary>
    /// Runs the mining of one ship: a cycle starts when it is in range, and at its end what the tools broke off goes
    /// into the hold.
    /// </summary>
    private void UpdateMining(ShipEntity ship, long nowMs)
    {
        if (ship.MineOreId == 0) return;
        var index = _ores.FindIndex(ore => ore.Id == ship.MineOreId);
        if (ship.IsDead || index < 0 || ship.Hangar is not { } hangar)
        {
            StopMining(ship);
            return;
        }
        var ore = _ores[index];
        if (Vector2.Distance(ship.PositionAt(nowMs), ore.Position) > MiningMath.Range)
        {
            // On its way there it waits; once it worked, or going somewhere else, it gave the asteroid up.
            var coming = ship.MineCycleEndMs == 0 && ship.Move.IsMovingAt(nowMs) && Vector2.Distance(ship.Move.To, ore.Position) <= MiningMath.Range;
            if (!coming) StopMining(ship);
            return;
        }
        if (nowMs < ship.MineCycleEndMs) return;
        if (!MiningMath.Tools(hangar).Any()) // looked at only between cycles
        {
            StopMining(ship);
            return;
        }
        if (ship.MineCycleEndMs != 0)
        {
            var broken = MiningMath.Yield(hangar, ore.Type);
            // A part of a unit is a chance for a whole one.
            var units = Math.Max(1, (int)broken + (Random.NextDouble() < broken - (int)broken ? 1 : 0));
            units = Math.Min(units, Math.Min(ore.Amount, hangar.CargoRoom));
            if (units > 0)
            {
                hangar.Materials[ore.Type] = hangar.Materials.GetValueOrDefault(ore.Type) + units;
                ore.Amount -= units;
                _events.MaterialsChanged(ship);
                _skillXp.Mined(ship, ore.Type, units);
                Collected(ship, hangar, units, loot: false, byPet: false);
            }
            if (ore.Amount <= 0)
            {
                StopMining(ship);
                _ores.RemoveAt(index);
                ore.Field.Lying--;
                _events.OreCollected(ship, ore);
                return;
            }
            _events.OreSpawned(ore); // what is left of it
        }
        if (hangar.CargoRoom <= 0)
        {
            StopMining(ship);
            _events.CargoFull(ship);
            return;
        }
        var cycleMs = MiningMath.CycleMs(hangar);
        ship.MineCycleEndMs = nowMs + cycleMs;
        _events.Mining(ship, ore, cycleMs);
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
            ship.Brain?.Update(this, ship, nowMs);
            ship.PetBrain?.Update(this, ship, nowMs);
            if (ship.IsDead) continue; // a kamikaze pet is gone
            Fire(ship, nowMs);
            FireRockets(ship, nowMs);
            Regenerate(ship, nowMs);
            HurtInRadiation(ship, nowMs);
            _skillXp.Flown(ship, nowMs);
        }
        FlyRockets(nowMs);
        UpdateLoot(nowMs);
        UpdateOres(nowMs);

        foreach (var ship in _updateBuffer)
        {
            if (!ship.HealthDirty) continue;
            ship.HealthDirty = false;
            if (!ship.IsDead) _events.HealthChanged(ship);
        }
        foreach (var ship in _updateBuffer) ReportProgress(ship, nowMs);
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
        if (target.OwnerId != ship.Id) ship.LastAttackMs = nowMs; // firing at its own pet is no fight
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
                // Out of laser ammunition: stops attacking (the target stays locked), unless rockets go on.
                if (hangar.AutoRockets && LoadoutMath.Launchers(hangar).Any()
                    && AmmoCatalog.Rockets.Any(type => hangar.AmmoCount(type) > 0)) return;
                ship.Attacking = false;
                _events.CombatStateChanged(ship);
                return;
            }
            multiplier *= HangarRules.ConsumeLaserBoost(hangar, lasers, out var used);
            if (used) _events.MaterialsChanged(ship);
        }
        var hit = CombatMath.RollHit(Random, stats.HitChance);
        ship.Tally.Shots++;
        if (hit) ship.Tally.ShotHits++;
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
        if (BonusOf(owner, BonusKind.Loot) is > 0 and var more)
            foreach (var type in drop.Keys.ToList())
            {
                // A part of a unit is a chance for a whole one, so small boxes gain as much on average.
                var units = drop[type] * (1f + more);
                drop[type] = (int)units + (Random.NextDouble() < units - (int)units ? 1 : 0);
            }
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
        UpdateRichOre(nowMs);
        foreach (var ship in _ships.Values)
        {
            UpdateMining(ship, nowMs);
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

    /// <summary>
    /// The map's rich fields (<see cref="RichOre"/>), one at a time: turns one up when its time comes; takes it away once
    /// it is empty or its time is over, and sets when the next one comes.
    /// </summary>
    private void UpdateRichOre(long nowMs)
    {
        if (_richOre is not { } rich) return;
        if (_nextRichMs < 0) _nextRichMs = nowMs + Random.Next(rich.MinPauseMs, rich.MaxPauseMs + 1);
        if (_richField is { } field)
        {
            if (field.Lying > 0 && nowMs < _richUntilMs) return;
            foreach (var ore in _ores.Where(ore => ore.Field == field).ToList())
            {
                _ores.Remove(ore);
                _events.OreVanished(ore);
            }
            _richField = null;
            _nextRichMs = nowMs + Random.Next(rich.MinPauseMs, rich.MaxPauseMs + 1);
            return;
        }
        if (nowMs < _nextRichMs) return;
        var center = RichOrePlace(rich.Radius);
        _richField = new OreField(new OreFieldConfig(center, rich.Radius, rich.Count, 0, rich.Crystals), Definition);
        _richUntilMs = nowMs + rich.LifetimeMs;
        for (var i = 0; i < rich.Count; i++) GrowOre(_richField);
        for (var i = 0; i < rich.Rocks; i++) GrowOre(_richField, rock: true);
        _events.RichOreAppeared(center);
    }

    /// <summary>A random place for a rich field, inside the edges and clear of the gates (as far as a few tries find one).</summary>
    private Vector2 RichOrePlace(float radius)
    {
        Vector2 place = default;
        for (var i = 0; i < 30; i++)
        {
            place = Definition.At(new Vector2(0.1f + 0.8f * Random.NextSingle(), 0.1f + 0.8f * Random.NextSingle()));
            if (Definition.Gates.All(gate => Vector2.Distance(gate.Position, place) > NpcBrain.GateKeepOut + radius)) break;
        }
        return place;
    }

    private void GrowOre(OreField field, bool rock = false)
    {
        rock |= field.Config.Rocks;
        var type = field.Config.Crystals is { Count: > 0 } crystals ? MaterialCatalog.RollCrystal(Random, crystals) : MaterialCatalog.RollCrystal(Random);
        var ore = new Ore
        {
            Id = _nextOreId++, Type = type, Rock = rock,
            Amount = rock ? MaterialCatalog.RollRockAmount(type, Random) : MaterialCatalog.RollOreAmount(type, Random),
            Position = field.RandomPoint(Random), Field = field,
        };
        _ores.Add(ore);
        field.Lying++;
        _events.OreSpawned(ore);
    }

    private bool IsSheltered(ShipEntity ship, ShipEntity target, long nowMs) =>
        IsInSafeZone(ship, nowMs) || (target.IsPlayerSide && IsInSafeZone(target, nowMs));

    /// <summary>
    /// A player's rocket launchers (<see cref="LoadoutMath.Launchers"/>) load together, fighting or not, and stay loaded.
    /// Loaded, they all fire at once, one of the selected rockets each (<see cref="HangarState.SelectedRocket"/>), at the
    /// target the ship attacks in <see cref="CombatMath.RocketRange"/>, unless the pilot turned rockets off
    /// (<see cref="HangarState.AutoRockets"/>). Without rockets they wait. Their state goes to the pilot when it changes
    /// (<see cref="IMapEvents.LaunchersChanged"/>).
    /// </summary>
    private void FireRockets(ShipEntity ship, long nowMs)
    {
        if (ship.Hangar is not { } hangar) return;
        var (launchers, reloadMs) = ship.Launchers ??= (LoadoutMath.Launchers(hangar).ToList(), LoadoutMath.LauncherReloadMs(hangar));
        if (launchers.Count > 0)
        {
            if (hangar.PickRocketInStock()) _events.AmmoChanged(ship, hangar.SelectedRocket);
            // Other rockets chosen (or picked when the old ones ran out): the launchers load again from the start.
            if (ship.LoadedRocket is { } was && was != hangar.SelectedRocket) ship.NextRocketMs = nowMs + reloadMs;
            ship.LoadedRocket = hangar.SelectedRocket;
            if (ship.Attacking && hangar.AutoRockets && nowMs >= ship.NextRocketMs
                && hangar.AmmoCount(hangar.SelectedRocket) > 0
                && Find(ship.TargetId) is { IsDead: false } target && MayAttack(ship, target)
                && Vector2.Distance(ship.PositionAt(nowMs), target.PositionAt(nowMs)) <= CombatMath.RocketRange
                && !IsSheltered(ship, target, nowMs)) // without a valid target Fire() clears the lock
            {
                ship.NextRocketMs = nowMs + reloadMs;
                Launch(ship, target, launchers, nowMs);
            }
        }
        var state = launchers.Count == 0
            ? default
            : new LauncherPacket(ship.NextRocketMs, reloadMs, (byte)Math.Min(byte.MaxValue, launchers.Count));
        if (state == ship.LauncherState) return;
        ship.LauncherState = state;
        _events.LaunchersChanged(ship);
    }

    /// <summary>Fires one selected rocket from each launcher (the best ones first when there are fewer rockets).</summary>
    private void Launch(ShipEntity ship, ShipEntity target, List<OwnedItem> launchers, long nowMs)
    {
        var hangar = ship.Hangar!;
        var type = hangar.SelectedRocket;
        var count = HangarRules.Take(hangar, type, launchers.Count);
        if (count == 0) return;
        hangar.PickRocketInStock(); // the next ones are of another kind if this one ran out
        _events.AmmoChanged(ship, type);
        launchers.Sort((a, b) => Mastery.Factor(hangar.Skills, b.Type).CompareTo(Mastery.Factor(hangar.Skills, a.Type)));
        var from = ship.PositionAt(nowMs);
        var aim = target.PositionAt(nowMs);
        var seed = (ushort)Random.Next(ushort.MaxValue + 1);
        var pyroxUsed = false;
        var hitChance = SkillBonuses.HitChance(RocketHitChance, BonusOf(ship, BonusKind.RocketMisses));
        var volley = 0;
        for (var i = 0; i < count; i++)
        {
            var boost = HangarRules.ConsumeRocketBoost(hangar);
            pyroxUsed |= boost > 1f;
            var damage = (int)MathF.Round(LoadoutMath.RocketDamage(hangar, type, launchers[i].Type) * boost);
            volley += damage;
            _rockets.Add(new Rocket
            {
                AttackerId = ship.Id,
                TargetId = target.Id,
                Damage = damage,
                Launcher = launchers[i].Type,
                ExpiresMs = nowMs + CombatMath.RocketLifetimeMs,
                LaunchedMs = nowMs,
                HitChance = hitChance,
                Position = from,
                Heading = RocketFlight.LaunchHeading(from, aim, RocketFlight.LaunchAngle(seed, i, count)),
            });
        }
        if (pyroxUsed) _events.MaterialsChanged(ship);
        ship.Tally.Rockets += count;
        _skillXp.RocketsFired(ship, target, volley, nowMs);
        ship.LastRocketTargetId = target.Id;
        ship.LastRocketMs = nowMs;
        if (target.OwnerId != ship.Id) ship.LastAttackMs = nowMs;
        _events.RocketsFired(ship, target, count, seed);
    }

    /// <summary>
    /// The ship's course from here on to where it was going, at the speed it may fly now (the pet's smooth start and
    /// stop kept, from the speed it has).
    /// </summary>
    private static MoveState Continued(ShipEntity ship, long nowMs)
    {
        var move = ship.Move;
        return new MoveState(ship.PositionAt(nowMs), move.To, ship.Stats.Speed, nowMs,
            move.Accel > 0f ? move.SpeedAt(nowMs) : 0f, move.Accel);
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
            if (Find(rocket.AttackerId) is { } shooter) shooter.Tally.RocketHits++;
            Damage(target, rocket.Damage, Find(rocket.AttackerId), nowMs, DamageSource.Rocket, rocket.Launcher);
        }
    }

    internal void Damage(ShipEntity target, int damage, ShipEntity? attacker, long nowMs,
        DamageSource source = DamageSource.Laser, ItemType? launcher = null)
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
            var done = result.HullDamage + result.ShieldDamage;
            (attacker.IsPet ? Find(attacker.OwnerId) ?? attacker : attacker).Tally.Dealt += done;
            target.Tally.Taken += done;
            _skillXp.DamageDone(attacker, target, result, source, launcher, nowMs);
            _skillXp.DamageTaken(target, attacker, result, nowMs);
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
            rewarded.Tally.Kills++;
            _events.Rewarded(rewarded, ship.Stats.XpReward, ship.Stats.CreditReward, eter);
            DropLoot(ship, rewarded, nowMs);
            if (rewarded.Hangar is { } pilot)
            {
                if (QuestRules.OnKill(pilot.Quests, ship.Type)) QuestMoved(rewarded);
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
            ship.Tally.Deaths++;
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
        ship.Move = MoveState.Stationary(RandomSpawnPoint(), nowMs);
        ship.LastDamagedMs = long.MinValue / 2;
        ship.FlownFrom = null;
        ship.XpDamage.Clear();
        ship.ShieldRepairXp = 0;
        _events.ShipSpawned(ship);
        if (ship.Hangar is { Pet.Out: true, CanUsePet: true } && ship.PetId == 0) SpawnPet(ship, nowMs);
    }

    /// <summary>
    /// The radiation zone, past the map's edges: a player or a pet there takes <see cref="WorldConfig.RadiationDamageShare"/> of its hull every
    /// <see cref="WorldConfig.RadiationDamageEveryMs"/> (straight to the hull, the shield does not stop it; the first
    /// <see cref="WorldConfig.RadiationGraceMs"/> after going in). Creatures are not hurt.
    /// </summary>
    private void HurtInRadiation(ShipEntity ship, long nowMs)
    {
        if (!ship.IsPlayerSide || Definition.Contains(ship.PositionAt(nowMs)))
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

    /// <summary>Out of combat, shield and then hull fill up again in one-second steps; a pilot's skills help the shield.</summary>
    private void Regenerate(ShipEntity ship, long nowMs)
    {
        if (nowMs < ship.NextRegenMs) return;
        ship.NextRegenMs = nowMs + RegenStepMs;

        var stats = ship.Stats;
        var sinceDamage = nowMs - ship.LastDamagedMs;
        if (ship.Shield < stats.MaxShield
            && sinceDamage >= CombatMath.ShieldRegenDelayMs * (1f - BonusOf(ship, BonusKind.RegenStart)))
        {
            var missing = stats.MaxShield - ship.Shield;
            var points = Math.Min(missing, CombatMath.RegenAmount(stats.MaxShield,
                CombatMath.ShieldRegenPerSecond * (1f + BonusOf(ship, BonusKind.ShieldRegen))));
            ship.Shield += points;
            ship.HealthDirty = true;
            _skillXp.Regenerated(ship, points, missing);
        }
        if (sinceDamage >= CombatMath.HullRegenDelayMs && ship.Hull < stats.MaxHull)
        {
            ship.Hull = Math.Min(stats.MaxHull,
                ship.Hull + CombatMath.RegenAmount(stats.MaxHull, CombatMath.HullRegenPerSecond));
            ship.HealthDirty = true;
        }
    }

    private Vector2 RandomSpawnPoint() => Definition.RandomSpawnPoint(Random);
}
