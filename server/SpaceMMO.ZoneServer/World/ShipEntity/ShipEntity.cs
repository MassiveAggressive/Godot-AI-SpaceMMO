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

    /// <summary>The pilot's clan tag, shown before its name; empty when not in a clan (and for NPCs).</summary>
    public string ClanTag { get; internal set; } = "";

    public MoveState Move { get; internal set; }
    public int Hull { get; internal set; }
    public int Shield { get; internal set; }
    /// <summary>
    /// The configuration <see cref="Shield"/> belongs to, and the shield each configuration had when it was left
    /// (index config - 1; -1: full). Switching configurations brings back the other one's shield, not this one's.
    /// </summary>
    internal int ShieldConfig { get; set; }
    internal int[] ConfigShield { get; } = [-1, -1];

    /// <summary>Destroyed: an NPC is then removed, a player ship waits for <see cref="RespawnAtMs"/>.</summary>
    public bool IsDead { get; internal set; }
    public long RespawnAtMs { get; internal set; }

    /// <summary>Locked target (0 = none) and whether the ship fires at it.</summary>
    public int TargetId { get; internal set; }
    public bool Attacking { get; internal set; }
    /// <summary>The loot box the player sent the ship to (0 none): collected once the ship is on it.</summary>
    public int CollectLootId { get; internal set; }
    /// <summary>The ore crystal the player sent the ship to (0 none): picked up once the ship is on it, if still there.</summary>
    public int CollectOreId { get; internal set; }
    /// <summary>
    /// Since when (server ms) the ship has been on what it was sent to collect, taking it
    /// (<see cref="MaterialCatalog.LootGatherMs"/>, <see cref="MaterialCatalog.GatherMs"/>); 0 while not on it.
    /// </summary>
    internal long GatherSinceMs { get; set; }
    internal long NextFireMs { get; set; }
    /// <summary>When the rocket launcher may fire again, and the rockets it is loading (null: not known yet).</summary>
    internal long NextRocketMs { get; set; }
    internal AmmoType? LoadedRocket { get; set; }
    /// <summary>
    /// Rockets loaded in the multi rocket launcher (a player's are kept in its hangar, so they stay loaded across
    /// maps, <see cref="HangarState.SalvoLoaded"/>), and when the next one is loaded.
    /// </summary>
    internal int RocketsLoaded
    {
        get => Hangar?.SalvoLoaded ?? _rocketsLoaded;
        set
        {
            if (Hangar is { } hangar) hangar.SalvoLoaded = value;
            else _rocketsLoaded = value;
        }
    }
    private int _rocketsLoaded;
    internal long NextLoadMs { get; set; }
    /// <summary>The pilot launched rockets (Space); handled in the next tick.</summary>
    internal bool RocketsRequested { get; set; }
    /// <summary>The pilot fired the multi rocket launcher's loaded rockets (its quick bar slot); next tick.</summary>
    internal bool SalvoRequested { get; set; }
    /// <summary>When the mine layer may lay again.</summary>
    internal long NextMineMs { get; set; }
    /// <summary>When the teleporter may be used again (kept by the session across maps).</summary>
    internal long NextTeleportMs { get; set; }
    /// <summary>The map a teleport under way takes the ship to (0: none), and when.</summary>
    internal int TeleportMapId { get; set; }
    internal long TeleportAtMs { get; set; }
    /// <summary>The launchers' state last reported to the pilot (<see cref="Map"/> reports it when it changes).</summary>
    internal LauncherPacket LauncherState { get; set; }

    /// <summary>A slowing mine's effect: the share of the speed left (1 = none) until <see cref="SlowUntilMs"/>.</summary>
    internal float SlowFactor { get; set; } = 1f;
    internal long SlowUntilMs { get; set; }

    /// <summary>The speed the ship moves at now: its own, slowed while a mine's effect lasts.</summary>
    public float MoveSpeed => Stats.Speed * SlowFactor;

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
    public int Drones => Hangar is { } hangar ? DroneLook.Pack(hangar.Drones, hangar.ActiveFormation) : 0;

    public EntitySpawnPacket ToSpawnPacket() =>
        new(Id, Kind, Type, Name, Move, Hull, Shield, Stats.MaxHull, Stats.MaxShield, Faction, ClanTag, Drones, OwnerId);
}
