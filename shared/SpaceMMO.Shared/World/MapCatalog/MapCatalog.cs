using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// The maps of the world. Each faction (1 Helion, 2 Vanta, 3 Kestrel) has eight maps, "f-1" .. "f-8", with a base
/// station on f-1 (its home, where new pilots start) and on f-8. f-1 leads to f-2; f-2, f-3 and f-4 are all linked
/// to each other; f-4 leads to the shared 4-1 in the middle, which leads on to every faction's f-5; f-5 .. f-8 are
/// all linked to each other. So the way from f-4 to f-5 goes through 4-1, where the factions meet. Beyond 4-1 lie
/// 4-2 (<see cref="UberMap"/>, the only map with the uber NPCs) and, beyond it, 4-3 (<see cref="DeepMap"/>, the
/// bosses' map). Players may fight players of other factions everywhere (stations' safe zones aside). Anyone may
/// visit any map.
/// <para>
/// From 4-3 a one-way gate leads to the pirate maps (<see cref="Pirate"/>, region 5): 5-1, then 5-2 (an outpost
/// station, <see cref="MapDefinition.Outpost"/>), then 5-3, whose gate leads back to 4-3. Every link of that ring goes
/// one way only: the gate on the far side is <see cref="GateDefinition.ExitOnly"/>.
/// </para>
/// </summary>
public static class MapCatalog
{
    /// <summary>The shared map in the middle (4-1).</summary>
    public const int Crossing = 41;
    /// <summary>4-2, reached from 4-1: the only map with the uber NPCs.</summary>
    public const int UberMap = 42;
    /// <summary>4-3, reached from 4-2: the bosses' map.</summary>
    public const int DeepMap = 43;
    /// <summary>The pirates' region in map codes (5-1 .. 5-3).</summary>
    public const int PirateRegion = 5;
    /// <summary>5-1, reached one way from 4-3.</summary>
    public const int PirateGate = 51;
    /// <summary>5-2, the outpost: a station without hangar, where ore is traded for energy.</summary>
    public const int PirateOutpost = 52;
    /// <summary>5-3, the ore fields; its gate leads back to 4-3.</summary>
    public const int PirateFields = 53;

    // Gate spots on a map, away from the station in the middle.
    private static readonly Vector2 North = new(1000, 120);
    private static readonly Vector2 South = new(1000, 1080);
    private static readonly Vector2 East = new(1850, 600);
    private static readonly Vector2 West = new(150, 600);
    private static readonly Vector2 NorthEast = new(1800, 170);
    private static readonly Vector2 NorthWest = new(200, 170);
    private static readonly Vector2 SouthEast = new(1800, 1030);
    private static readonly Vector2 SouthWest = new(200, 1030);

    /// <summary>
    /// Where each map of a faction has its gate to another (by map number; 0 is 4-1). The f-2/f-3/f-4 triangle and
    /// the f-5..f-8 square are laid out so each gate sits on the side its map lies on.
    /// </summary>
    private static readonly Dictionary<int, (int To, Vector2 At)[]> FactionGates = new()
    {
        [1] = [(2, East)],
        [2] = [(1, West), (3, NorthEast), (4, SouthEast)],
        [3] = [(2, SouthWest), (4, South)],
        [4] = [(2, NorthWest), (3, North), (0, East)],
        [5] = [(0, West), (6, North), (7, NorthEast), (8, East)],
        [6] = [(5, South), (7, East), (8, SouthEast)],
        [7] = [(6, West), (5, SouthWest), (8, South)],
        [8] = [(5, West), (6, NorthWest), (7, North)],
    };

    /// <summary>Where 4-1 has its gates to each faction's f-4 and f-5: Helion west, Vanta east, Kestrel north/south.</summary>
    private static Vector2 CrossingGate(Faction faction, int number) => (faction, number) switch
    {
        (Faction.Helion, 4) => NorthWest,
        (Faction.Helion, _) => SouthWest,
        (Faction.Vanta, 4) => NorthEast,
        (Faction.Vanta, _) => SouthEast,
        (_, 4) => North,
        _ => South,
    };

    public static readonly IReadOnlyList<MapDefinition> All = Build();

    /// <summary>The map a new pilot starts on, and tests use by default.</summary>
    public static MapDefinition Default => All[0];

    /// <summary>Map id of a code: faction number 1..3 (4 for the shared maps, 5 for the pirates') and map number.</summary>
    public static int IdOf(int region, int number) => region * 10 + number;

    /// <summary>The faction's number in map codes (Helion 1, Vanta 2, Kestrel 3).</summary>
    public static int RegionOf(Faction faction) => faction switch
    {
        Faction.Helion => 1,
        Faction.Vanta => 2,
        _ => 3,
    };

    public static bool Exists(int mapId) => Find(mapId) is not null;

    public static MapDefinition? Find(int mapId)
    {
        foreach (var map in All)
            if (map.Id == mapId) return map;
        return null;
    }

    public static MapDefinition Get(int mapId) =>
        Find(mapId) ?? throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "No such map.");

    /// <summary>The faction's home map, f-1 (where its new pilots start).</summary>
    public static int HomeOf(Faction faction) => IdOf(RegionOf(faction), 1);

    /// <summary>
    /// Where a pilot of <paramref name="faction"/> destroyed on <paramref name="mapId"/> comes back: at the map's own
    /// station if it is one of the faction's bases, otherwise at the nearer of its two bases (f-1 up to tier 4,
    /// f-8 beyond).
    /// </summary>
    public static int RespawnMapFor(Faction faction, int mapId)
    {
        var map = Find(mapId);
        if (map is { HasStation: true } && map.Owner == faction) return map.Id;
        return IdOf(RegionOf(faction), map is { Tier: >= 5 } ? 8 : 1);
    }

    /// <summary>
    /// The map to put a pilot on: its saved map if that still exists, otherwise its faction's home map.
    /// </summary>
    public static int Resolve(int savedMapId, Faction faction) => Exists(savedMapId) ? savedMapId : HomeOf(faction);

    /// <summary>
    /// Where a ship that jumps through <paramref name="gate"/> comes out: in the middle of the gate on the other
    /// side (it could jump straight back, but only if the player asks).
    /// </summary>
    public static (int MapId, Vector2 Position) Arrival(GateDefinition gate)
    {
        var exit = Get(gate.TargetMapId).FindGate(gate.TargetGateId)?.Position ?? WorldConfig.SpawnCenter;
        return (gate.TargetMapId, WorldConfig.ClampToMap(exit));
    }

    /// <summary>A gate's id: its map's id and the id of the map it leads to (unique: two maps share one link).</summary>
    private static int GateId(int from, int to) => from * 100 + to;

    /// <summary>
    /// A one-way link from <paramref name="from"/> (its gate at <paramref name="at"/>) to <paramref name="to"/>, coming
    /// out of an exit-only gate at <paramref name="exitAt"/>.
    /// </summary>
    private static (GateDefinition Gate, GateDefinition Exit) OneWay(int from, Vector2 at, int to, Vector2 exitAt) =>
        (new GateDefinition(GateId(from, to), at, to, GateId(to, from)),
         new GateDefinition(GateId(to, from), exitAt, from, GateId(from, to)) { ExitOnly = true });

    private static MapDefinition Pirate(int id, bool hasStation, IReadOnlyList<GateDefinition> gates) =>
        new(id, $"{PirateRegion}-{id % 10}", HomeOf: null, hasStation, PvpAllowed: true, gates)
        {
            Tier = 8,
            Pirate = true,
            Outpost = hasStation,
        };

    private static MapDefinition[] Build()
    {
        var maps = new List<MapDefinition>();
        foreach (var faction in Factions.All)
        {
            var region = RegionOf(faction);
            for (var number = 1; number <= 8; number++)
            {
                var id = IdOf(region, number);
                var gates = FactionGates[number].Select(link =>
                {
                    var to = link.To == 0 ? Crossing : IdOf(region, link.To);
                    return new GateDefinition(GateId(id, to), link.At, to, GateId(to, id));
                }).ToList();
                maps.Add(new MapDefinition(id, $"{region}-{number}", number == 1 ? faction : null,
                    HasStation: number is 1 or 8, PvpAllowed: true, gates)
                {
                    Owner = faction,
                    Tier = number,
                });
            }
        }

        var crossingGates = new List<GateDefinition>();
        foreach (var faction in Factions.All)
        foreach (var number in new[] { 4, 5 })
        {
            var to = IdOf(RegionOf(faction), number);
            crossingGates.Add(new GateDefinition(GateId(Crossing, to), CrossingGate(faction, number), to,
                GateId(to, Crossing)));
        }
        crossingGates.Add(new GateDefinition(GateId(Crossing, UberMap), East, UberMap, GateId(UberMap, Crossing)));
        maps.Add(new MapDefinition(Crossing, "4-1", HomeOf: null, HasStation: false, PvpAllowed: true, crossingGates)
        {
            Tier = 4,
        });
        maps.Add(new MapDefinition(UberMap, "4-2", HomeOf: null, HasStation: false, PvpAllowed: true,
            [
                new GateDefinition(GateId(UberMap, Crossing), West, Crossing, GateId(Crossing, UberMap)),
                new GateDefinition(GateId(UberMap, DeepMap), East, DeepMap, GateId(DeepMap, UberMap)),
            ])
        {
            Tier = 7,
        });
        // The pirates' ring: 4-3 -> 5-1 -> 5-2 -> 5-3 -> 4-3, one way all round.
        var (toPirates, intoPirates) = OneWay(DeepMap, East, PirateGate, West);
        var (toOutpost, intoOutpost) = OneWay(PirateGate, East, PirateOutpost, West);
        var (toFields, intoFields) = OneWay(PirateOutpost, East, PirateFields, West);
        var (homeward, outOfPirates) = OneWay(PirateFields, East, DeepMap, South);
        maps.Add(new MapDefinition(DeepMap, "4-3", HomeOf: null, HasStation: false, PvpAllowed: true,
            [new GateDefinition(GateId(DeepMap, UberMap), West, UberMap, GateId(UberMap, DeepMap)), toPirates, outOfPirates])
        {
            Tier = 7,
        });
        maps.Add(Pirate(PirateGate, hasStation: false, [intoPirates, toOutpost]));
        maps.Add(Pirate(PirateOutpost, hasStation: true, [intoOutpost, toFields]));
        maps.Add(Pirate(PirateFields, hasStation: false, [intoFields, homeward]));
        return maps.ToArray();
    }
}
