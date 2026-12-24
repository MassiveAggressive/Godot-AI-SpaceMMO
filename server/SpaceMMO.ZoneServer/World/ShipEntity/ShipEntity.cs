using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A ship on a map, player or NPC. Its position is not stored: it follows from <see cref="Move"/> and the time.
/// Changed only by <see cref="Map"/>, which reports every change through <see cref="IMapEvents"/>.
/// </summary>
public sealed class ShipEntity
{
    public ShipEntity(int id, EntityKind kind, ShipType type, string name, MoveState move, ShipStats? stats = null)
    {
        Id = id;
        Kind = kind;
        Type = type;
        Name = name;
        Stats = stats ?? ShipCatalog.Get(type);
        Move = move;
        Hull = Stats.MaxHull;
        Shield = Stats.MaxShield;
    }

    public int Id { get; }
    public EntityKind Kind { get; }
    public ShipType Type { get; internal set; }
    /// <summary>Which of its pilot's ships it is (a pilot may have several of a model).</summary>
    public ShipId ShipId { get; internal set; }
    public string Name { get; }
    /// <summary>For players, the catalog values plus equipment (<see cref="LoadoutMath"/>).</summary>
    public ShipStats Stats { get; internal set; }

    /// <summary>The pilot's hangar (equipment and ammunition); null for NPCs.</summary>
    public HangarState? Hangar { get; init; }

    /// <summary>The pilot's faction; 0 (none) for NPCs.</summary>
    public Faction Faction { get; init; }
    public bool IsPlayer => Kind == EntityKind.PlayerShip;
    public bool IsPet => Kind == EntityKind.Pet;
    /// <summary>A player or a player's pet: the side that fights NPCs and, on PvP maps, other factions.</summary>
    public bool IsPlayerSide => Kind is EntityKind.PlayerShip or EntityKind.Pet;

    /// <summary>For a pet, its pilot's ship; 0 otherwise.</summary>
    public int OwnerId { get; init; }
    /// <summary>For a player, its pet out in space (0 none).</summary>
    internal int PetId { get; set; }
    /// <summary>The last ship that damaged this one, and when (the defending pet answers it).</summary>
    internal int LastAttackerId { get; set; }
    internal long LastAttackedMs { get; set; } = long.MinValue / 2;
    /// <summary>
    /// The last ship this one fired rockets at, and when: a pilot firing only rockets attacks too (the pet joins in).
    /// Only means something on this map (a ship arriving elsewhere has fired at nothing there).
    /// </summary>
    internal int LastRocketTargetId { get; set; }
    /// <summary>When a player's ship came onto this map (a gate takes it only <see cref="SpaceMMO.Shared.World.WorldConfig.GateCooldownMs"/> later).</summary>
    internal long ArrivedMs { get; init; }
    internal long LastRocketMs { get; set; } = long.MinValue / 2;
    /// <summary>AI of a pet; null otherwise.</summary>
    internal PetBrain? PetBrain { get; init; }

    // ---- Skill XP (see SkillXp) ----

    /// <summary>How much of the damage each pilot (by ship id) did to this ship has counted for XP: at most its whole health.</summary>
    internal Dictionary<int, int> XpDamage { get; } = new();
    /// <summary>What a player already earned within the hour from sources that count only so much.</summary>
    internal XpLimits XpLimits { get; } = new();
    /// <summary>When a player's ship last fired. Not carried to another map: nobody fights there yet.</summary>
    internal long LastAttackMs { get; set; } = long.MinValue / 2;
    /// <summary>What a player's shield learnt from hits it has not regenerated yet: shield management earns it as the points come back.</summary>
    internal double ShieldRepairXp { get; set; }
    /// <summary>The pilot's fights, for the server's log (its session's, <see cref="SkillMeter.Tally"/>).</summary>
    internal FightTally Tally { get; set; } = new();
    /// <summary>
    /// A player's skills or quests moved on since they were last reported, the skills and item models that rose since, and when the next
    /// report is due (0: at once; <see cref="Map.ReportProgress"/>).
    /// </summary>
    internal bool ProgressDirty { get; set; }
    internal HashSet<SpaceMMO.Shared.Progression.SkillType> RaisedSkills { get; } = new();
    internal HashSet<ItemType> RaisedModels { get; } = new();
    internal long NextProgressMs { get; set; }

    /// <summary>The pilot's clan tag, shown before its name; empty when not in a clan (and for NPCs).</summary>
    public string ClanTag { get; internal set; } = "";

    public MoveState Move { get; internal set; }
    public int Hull { get; internal set; }
    public int Shield { get; internal set; }

    /// <summary>Destroyed: an NPC is then removed, a player ship waits for <see cref="RespawnAtMs"/>.</summary>
    public bool IsDead { get; internal set; }
    public long RespawnAtMs { get; internal set; }

    /// <summary>Locked target (0 = none) and whether the ship's lasers fire at it.</summary>
    public int TargetId { get; internal set; }
    public bool Attacking { get; internal set; }
    /// <summary>The pilot attacks with the rockets (<see cref="Map.SetRocketAttack"/>), whether the lasers fire or not.</summary>
    public bool RocketAttack { get; internal set; }
    /// <summary>It attacks its target, with either.</summary>
    public bool Fighting => Attacking || RocketAttack;

    internal void CeaseFire()
    {
        Attacking = false;
        RocketAttack = false;
        Selective = false;
        LaserSet = null;
        LauncherSet = null;
        Volley = null;
    }

    // ---- Weapons turned on one by one (Map.SetWeapons) ----

    /// <summary>
    /// The pilot turned weapons on or off one by one: launchers then do not join the lasers by themselves. The sets hold
    /// the ids of the items that are on (<see cref="WeaponsPacket.Drones"/> for the drones' lasers); null: all of them.
    /// </summary>
    internal bool Selective { get; set; }
    /// <summary>The lasers that fire while <see cref="Attacking"/>.</summary>
    internal HashSet<int>? LaserSet { get; set; }
    /// <summary>The launchers that fire while <see cref="RocketAttack"/>.</summary>
    internal HashSet<int>? LauncherSet { get; set; }
    /// <summary>The tools that work while <see cref="MineOreId"/> is set.</summary>
    internal HashSet<int>? ToolSet { get; set; }
    /// <summary>What the lasers of <see cref="LaserSet"/> do, worked out once; cleared with it and whenever the loadout changes.</summary>
    internal LaserVolley? Volley { get; set; }
    /// <summary>The loot box the player sent the ship to (0 none): collected once the ship is on it.</summary>
    public int CollectLootId { get; internal set; }
    /// <summary>
    /// Since when (server ms) the ship has been on what it was sent to collect, taking it
    /// (<see cref="MaterialCatalog.LootGatherMs"/>); 0 while not on it.
    /// </summary>
    internal long GatherSinceMs { get; set; }
    /// <summary>The ore the player's mining tools are on (0 none), and when their cycle ends (0: out of range).</summary>
    public int MineOreId { get; internal set; }
    internal long MineCycleEndMs { get; set; }
    /// <summary>The tools the running cycle started with: one turned on later joins the next one.</summary>
    internal List<OwnedItem> CycleTools { get; set; } = [];
    internal long NextFireMs { get; set; }
    private long _rocketsReadyMs;
    private readonly Dictionary<int, long> _rocketReadyMs = new();
    /// <summary>When the rocket launchers are all loaded; setting it loads them together. Another map gets only this (<see cref="ShipCarry"/>).</summary>
    internal long NextRocketMs
    {
        get => _rocketReadyMs.Count == 0 ? _rocketsReadyMs : Math.Max(_rocketsReadyMs, _rocketReadyMs.Values.Max());
        set
        {
            _rocketsReadyMs = value;
            _rocketReadyMs.Clear();
            LaunchersMoved = true;
        }
    }
    /// <summary>When one launcher (by item id) is loaded.</summary>
    internal long RocketReadyMs(int launcher) => Math.Max(_rocketsReadyMs, _rocketReadyMs.GetValueOrDefault(launcher));
    /// <summary>A launcher fired: it is loaded again at <paramref name="readyMs"/>.</summary>
    internal void LoadRocket(int launcher, long readyMs)
    {
        _rocketReadyMs[launcher] = readyMs;
        LaunchersMoved = true;
    }
    /// <summary>The launchers or their loading changed since <see cref="LauncherState"/> was last worked out.</summary>
    internal bool LaunchersMoved { get; set; } = true;
    /// <summary>With which rockets they are loaded (null: not known yet).</summary>
    internal AmmoType? LoadedRocket { get; set; }
    /// <summary>
    /// The rocket launchers in use and how long they load, worked out once: <see cref="Map.ApplyLoadout"/> clears it
    /// (null) whenever the equipment, the ship or the skills change.
    /// </summary>
    internal (List<OwnedItem> Items, int ReloadMs)? Launchers { get; set; }
    /// <summary>The launchers' state last reported to the pilot (<see cref="Map"/> reports it when it changes).</summary>
    internal LauncherPacket LauncherState { get; set; }

    internal long LastDamagedMs { get; set; } = long.MinValue / 2;
    internal long NextRegenMs { get; set; }
    /// <summary>
    /// When a player or pet in the radiation zone (past the map's edges) takes damage next (0: on the map). Not carried
    /// to another map: a ship always arrives on the map.
    /// </summary>
    internal long RadiationDamageAtMs { get; set; }

    /// <summary>Hull or shield changed this tick; the map reports it once at the end of the tick.</summary>
    internal bool HealthDirty { get; set; }

    /// <summary>Position when <see cref="InterestManager"/> last looked (once per tick).</summary>
    internal Vector2 ViewPosition { get; set; }

    /// <summary>Players who currently see this ship (kept by <see cref="InterestManager"/>).</summary>
    internal HashSet<Observer> Observers { get; } = new();

    /// <summary>AI of an NPC; null for players.</summary>
    internal NpcBrain? Brain { get; init; }

    public Vector2 PositionAt(long timeMs) => Move.PositionAt(timeMs);

    /// <summary>The player's drones as others see them (<see cref="DroneLook"/>); 0 for NPCs.</summary>
    public int Drones => Hangar is { } hangar ? DroneLook.Pack(hangar.FlyingDrones, hangar.ActiveFormation) : 0;

    public EntitySpawnPacket ToSpawnPacket() =>
        new(Id, Kind, Type, Name, Move, Hull, Shield, Stats.MaxHull, Stats.MaxShield, Faction, ClanTag, Drones, OwnerId);
}
