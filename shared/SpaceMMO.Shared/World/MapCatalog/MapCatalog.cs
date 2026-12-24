using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// The maps of the world: 42 planets of eight star systems (<see cref="StarSystemCatalog"/>) and their 42 moons. Each faction
/// (1 Helion, 2 Vanta, 3 Kestrel) has ten, "f-1" .. "f-10", with a base station on f-1 (its home, where new pilots
/// start) and on f-10. f-1 .. f-5 are its home system, f-6 .. f-10 the neighbouring one; the bases lie innermost and
/// the way out of a system is only on its outermost planet: f-5 leads to f-6, f-6 also to the shared 4-1. The six
/// shared maps (4-1 .. 4-6) are twice as wide: 4-1 is where the factions meet, 4-2 and 4-3 are the mining maps, 4-4
/// joins their ways, 4-5 (<see cref="UberMap"/>) alone holds the uber NPCs and 4-6 (<see cref="DeepMap"/>), innermost,
/// the strongest bosses. Players may fight players of other factions everywhere (stations' safe zones aside). Anyone
/// may visit any map. The links are listed in docs/YILDIZ-SISTEMLERI.md.
/// <para>
/// 4-1 also leads to the pirate maps (<see cref="Pirate"/>, region 5) and back: to 5-1, from there 5-2 or 5-3, both to
/// 5-4 (an outpost station, <see cref="MapDefinition.Outpost"/>), then 5-5 or 5-6, both back to 5-1. The links between
/// the pirate maps go one way only: the gate on the far side is <see cref="GateDefinition.ExitOnly"/>.
/// </para>
/// <para>
/// A moon ("1-2-1", the first moon of 1-2) is a small map with a single gate, to its planet and back. It has its
/// planet's owner and tier and one job (<see cref="MoonJob"/>); how many moons a planet has was rolled once
/// (<see cref="Moons"/>).
/// </para>
/// </summary>
public static class MapCatalog
{
    /// <summary>How many maps a faction has.</summary>
    public const int FactionMaps = 10;
    /// <summary>The last map of a faction's home system (f-1 .. f-5); pilots come back at f-1 up to here, at f-10 beyond.</summary>
    public const int LastStartingTier = 5;

    /// <summary>4-1, where the factions meet: the shared system's only way in and out.</summary>
    public const int Crossing = 401;
    /// <summary>4-2, a mining map.</summary>
    public const int MiningMap = 402;
    /// <summary>4-3, the richer and more dangerous mining map.</summary>
    public const int RichMiningMap = 403;
    /// <summary>4-4, where the ways through the mining maps meet.</summary>
    public const int OuterCrossing = 404;
    /// <summary>4-5: the only map with the uber NPCs.</summary>
    public const int UberMap = 405;
    /// <summary>4-6: the bosses' map, innermost of its system.</summary>
    public const int DeepMap = 406;
    /// <summary>The pirates' region in map codes (5-1 .. 5-6).</summary>
    public const int PirateRegion = 5;
    /// <summary>5-1, the pirates' only way in (from 4-1) and out.</summary>
    public const int PirateGate = 501;
    /// <summary>5-2, one of the two ways on.</summary>
    public const int PirateNorth = 502;
    /// <summary>5-3, the other.</summary>
    public const int PirateSouth = 503;
    /// <summary>5-4, the outpost: a station without hangar, where ore is traded for energy.</summary>
    public const int PirateOutpost = 504;
    /// <summary>5-5, the crystal fields; its gate leads back to 5-1.</summary>
    public const int PirateFields = 505;
    /// <summary>5-6, the strongest pirates; its gate leads back to 5-1.</summary>
    public const int PirateLair = 506;

    /// <summary>A moon map's size; the same shape as the others.</summary>
    public const float MoonWidth = 1400f;
    public const float MoonHeight = 840f;

    /// <summary>
    /// The planets' moons in order: M a mining moon, A a hunting one. Rolled at random once, 0 to 3 for each planet, with
    /// equal totals for the factions (ten moons, five of each); fixed since, because pilots are saved on them.
    /// </summary>
    private static readonly Dictionary<int, string> Moons = new()
    {
        [101] = "MM", [102] = "MM", [104] = "A", [106] = "A", [108] = "M", [109] = "AA", [110] = "A",
        [203] = "MA", [204] = "A", [205] = "A", [208] = "MAM", [210] = "MMA",
        [301] = "AMA", [303] = "M", [304] = "A", [305] = "M", [306] = "AM", [307] = "A", [310] = "M",
        [402] = "M", [403] = "AA", [406] = "MAA",
        [502] = "MAA", [503] = "M", [504] = "A", [506] = "M",
    };

    // Gate spots, as shares of the map's width and height, away from the station in the middle.
    private static readonly Vector2 North = new(0.5f, 0.1f);
    private static readonly Vector2 South = new(0.5f, 0.9f);
    private static readonly Vector2 East = new(0.925f, 0.5f);
    private static readonly Vector2 West = new(0.075f, 0.5f);
    private static readonly Vector2 NorthEast = new(0.9f, 0.14f);
    private static readonly Vector2 NorthWest = new(0.1f, 0.14f);
    private static readonly Vector2 SouthEast = new(0.9f, 0.86f);
    private static readonly Vector2 SouthWest = new(0.1f, 0.86f);
    /// <summary>Where a planet's gates to its moons are, in their order: on the long edges, clear of all the others.</summary>
    private static readonly Vector2[] MoonSpots = [new(0.3f, 0.1f), new(0.7f, 0.9f), new(0.7f, 0.1f)];

    /// <summary>
    /// Where each map of a faction has its gate to another (map numbers; above 100, a shared map): in the home system the
    /// inner planets lie to the west, in the outer one, entered from its outermost planet, to the east.
    /// </summary>
    private static readonly Dictionary<int, (int To, Vector2 At)[]> FactionGates = new()
    {
        [1] = [(2, NorthEast), (3, SouthEast)],
        [2] = [(1, West), (3, East)],
        [3] = [(1, West), (2, North), (4, NorthEast), (5, East)],
        [4] = [(3, West), (5, East)],
        [5] = [(3, West), (4, North), (6, East)],
        [6] = [(5, NorthWest), (Crossing, SouthWest), (7, NorthEast), (8, SouthEast)],
        [7] = [(6, West), (8, South)],
        [8] = [(6, West), (7, North), (9, NorthEast), (10, East)],
        [9] = [(8, SouthWest), (10, South)],
        [10] = [(8, West), (9, North)],
    };

    /// <summary>The two-way gates of the shared maps and 5-1; 4-1's to the factions' maps are added by <see cref="SideOf"/>.</summary>
    private static readonly Dictionary<int, (int To, Vector2 At)[]> SharedGates = new()
    {
        [Crossing] = [(MiningMap, North), (RichMiningMap, South), (PirateGate, East)],
        [MiningMap] = [(Crossing, West), (OuterCrossing, East)],
        [RichMiningMap] = [(Crossing, West), (OuterCrossing, East)],
        [OuterCrossing] = [(MiningMap, North), (RichMiningMap, South), (UberMap, East)],
        [UberMap] = [(OuterCrossing, West), (DeepMap, East)],
        [DeepMap] = [(UberMap, West)],
        [PirateGate] = [(Crossing, West)],
    };

    /// <summary>The pirates' one-way links: from (its gate) to (where ships come out).</summary>
    private static readonly (int From, Vector2 At, int To, Vector2 ExitAt)[] OneWayLinks =
    [
        (PirateGate, NorthEast, PirateNorth, West),
        (PirateGate, SouthEast, PirateSouth, West),
        (PirateNorth, East, PirateOutpost, NorthWest),
        (PirateSouth, East, PirateOutpost, SouthWest),
        (PirateOutpost, NorthEast, PirateFields, West),
        (PirateOutpost, SouthEast, PirateLair, West),
        (PirateFields, East, PirateGate, North),
        (PirateLair, East, PirateGate, South),
    ];

    /// <summary>On 4-1 Helion's gate lies in the northwest, Vanta's in the west, Kestrel's in the southwest.</summary>
    private static Vector2 SideOf(Faction faction) => faction switch
    {
        Faction.Helion => NorthWest,
        Faction.Vanta => West,
        _ => SouthWest,
    };

    public static readonly IReadOnlyList<MapDefinition> All = Build();

    private static readonly Dictionary<int, MapDefinition> ById = All.ToDictionary(map => map.Id);

    /// <summary>The map a new pilot starts on, and tests use by default.</summary>
    public static MapDefinition Default => All[0];

    /// <summary>
    /// Map id of a code: region (faction number 1..3, 4 for the shared maps, 5 for the pirates') x 100 + map number, so
    /// "2-10" is 210. (Until 2026-12-22 it was x 10; those ids, all below 100, no longer exist.)
    /// </summary>
    public static int IdOf(int region, int number) => region * 100 + number;

    /// <summary>Id of a planet's moon (1..3): region x 1000 + planet x 10 + moon, so "2-10-3" is 2103.</summary>
    public static int MoonIdOf(int planetId, int moon) => planetId / 100 * 1000 + planetId % 100 * 10 + moon;

    /// <summary>The map's number within its region (the second number of its code); 0 for a moon.</summary>
    public static int NumberOf(int mapId) => mapId >= 1000 ? 0 : mapId % 100;

    /// <summary>What a moon is called by its job, "" for a planet.</summary>
    public static string MoonTitle(MapDefinition map) => map.MoonJob switch
    {
        MoonJob.Mining => map.Pirate ? "Kristal uydusu" : "Maden uydusu",
        MoonJob.Hunting => "Av uydusu",
        _ => "",
    };

    /// <summary>The faction's number in map codes (Helion 1, Vanta 2, Kestrel 3).</summary>
    public static int RegionOf(Faction faction) => faction switch
    {
        Faction.Helion => 1,
        Faction.Vanta => 2,
        _ => 3,
    };

    public static bool Exists(int mapId) => ById.ContainsKey(mapId);

    public static MapDefinition? Find(int mapId) => ById.GetValueOrDefault(mapId);

    public static MapDefinition Get(int mapId) =>
        Find(mapId) ?? throw new ArgumentOutOfRangeException(nameof(mapId), mapId, "No such map.");

    /// <summary>The faction's home map, f-1 (where its new pilots start).</summary>
    public static int HomeOf(Faction faction) => IdOf(RegionOf(faction), 1);

    /// <summary>
    /// Where a pilot of <paramref name="faction"/> destroyed on <paramref name="mapId"/> comes back: at the map's own
    /// station if it is one of the faction's bases, otherwise at the nearer of its two bases: f-1 within a faction's home
    /// system (up to tier <see cref="LastStartingTier"/>), f-10 everywhere else.
    /// </summary>
    public static int RespawnMapFor(Faction faction, int mapId)
    {
        var map = Find(mapId);
        if (map is { HasStation: true } && map.Owner == faction) return map.Id;
        return IdOf(RegionOf(faction), map is null or { Owner: not null, Tier: <= LastStartingTier } ? 1 : FactionMaps);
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
        var target = Get(gate.TargetMapId);
        return (target.Id, target.Clamp(target.FindGate(gate.TargetGateId)?.Position ?? target.Center));
    }

    /// <summary>A gate's id: its map's id and the id of the map it leads to (unique: two maps share one link).</summary>
    private static int GateId(int from, int to) => from * 10000 + to;

    private static MapDefinition[] Build()
    {
        var maps = new List<MapDefinition>();
        foreach (var faction in Factions.All)
        {
            var region = RegionOf(faction);
            for (var number = 1; number <= FactionMaps; number++)
                maps.Add(new MapDefinition(IdOf(region, number), $"{region}-{number}", number == 1 ? faction : null,
                    HasStation: number is 1 or FactionMaps, PvpAllowed: true, [])
                {
                    Owner = faction,
                    Tier = number,
                });
        }
        foreach (var (id, tier) in new[]
                 {
                     (Crossing, 5), (MiningMap, 6), (RichMiningMap, 7), (OuterCrossing, 8), (UberMap, 9), (DeepMap, 10),
                 })
            maps.Add(new MapDefinition(id, $"4-{NumberOf(id)}", HomeOf: null, HasStation: false, PvpAllowed: true, [])
            {
                Tier = tier,
                Width = 2 * WorldConfig.DefaultMapWidth,
                Height = 2 * WorldConfig.DefaultMapHeight,
            });
        for (var id = PirateGate; id <= PirateLair; id++)
            maps.Add(new MapDefinition(id, $"{PirateRegion}-{NumberOf(id)}", HomeOf: null,
                HasStation: id == PirateOutpost, PvpAllowed: true, [])
            {
                Tier = 10,
                Pirate = true,
                Outpost = id == PirateOutpost,
            });
        foreach (var planet in maps.ToList())
        {
            var jobs = Moons.GetValueOrDefault(planet.Id, "");
            for (var moon = 1; moon <= jobs.Length; moon++)
                maps.Add(new MapDefinition(MoonIdOf(planet.Id, moon), $"{planet.Name}-{moon}", HomeOf: null,
                    HasStation: false, PvpAllowed: true, [])
                {
                    Owner = planet.Owner,
                    Tier = planet.Tier,
                    Pirate = planet.Pirate,
                    Planet = planet.Id,
                    MoonJob = jobs[moon - 1] == 'M' ? MoonJob.Mining : MoonJob.Hunting,
                    Width = MoonWidth,
                    Height = MoonHeight,
                });
        }
        return maps.Select(map => map with { Gates = GatesOf(map) }).ToArray();
    }

    /// <summary>The map's gates, from the tables above.</summary>
    private static List<GateDefinition> GatesOf(MapDefinition map)
    {
        var gates = new List<GateDefinition>();
        void Add(int to, Vector2 at, bool exitOnly = false) =>
            gates.Add(new GateDefinition(GateId(map.Id, to), map.At(at), to, GateId(to, map.Id)) { ExitOnly = exitOnly });

        if (map.Planet is { } planet)
        {
            Add(planet, West);
            return gates;
        }
        for (var moon = 1; moon <= Moons.GetValueOrDefault(map.Id, "").Length; moon++)
            Add(MoonIdOf(map.Id, moon), MoonSpots[moon - 1]);
        if (map.Owner is { } owner)
            foreach (var (to, at) in FactionGates[NumberOf(map.Id)])
                Add(to > 100 ? to : IdOf(RegionOf(owner), to), at);
        if (map.Id == Crossing)
            foreach (var faction in Factions.All) Add(IdOf(RegionOf(faction), 6), SideOf(faction));
        foreach (var (to, at) in SharedGates.GetValueOrDefault(map.Id, [])) Add(to, at);
        foreach (var link in OneWayLinks)
        {
            if (link.From == map.Id) Add(link.To, link.At);
            if (link.To == map.Id) Add(link.From, link.ExitAt, exitOnly: true);
        }
        return gates;
    }
}
