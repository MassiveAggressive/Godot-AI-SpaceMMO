using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// The maps of the world: 42 planets of eight star systems (<see cref="StarSystemCatalog"/>) and their 42 moons. Each faction
/// (1 Helion, 2 Vanta, 3 Kestrel) has ten, "f-1" .. "f-10", with a base station on f-1 (its home, where new pilots
/// start) and on f-10. f-1 .. f-5 are its home system, f-6 .. f-10 the neighbouring one; the bases lie innermost. The six
/// shared maps (4-1 .. 4-6) are twice as wide: 4-1 is where the factions meet, 4-2 and 4-3 are the mining maps, 4-5
/// (<see cref="UberMap"/>) alone holds the uber NPCs and 4-6 (<see cref="DeepMap"/>), innermost, the strongest bosses. The
/// pirate maps (<see cref="MapDefinition.Pirate"/>, 5-1 .. 5-6) have an outpost station on 5-4
/// (<see cref="MapDefinition.Outpost"/>). Players may fight players of other factions everywhere (safe zones aside).
/// Anyone may visit any map.
/// <para>
/// Within a star system ships warp to any planet or moon, always to one of its two towers
/// (<see cref="MapDefinition.Towers"/>, <see cref="WarpRules"/>). The way out of a system is the one portal in the middle
/// of its outermost planet (<see cref="MapDefinition.Portal"/>, <see cref="SystemLinks"/>). See docs/WARP-SISTEMI.md.
/// </para>
/// <para>
/// A moon ("1-2-1", the first moon of 1-2) is a small map. It has its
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
    /// <summary>4-4, a hunting map between the mining maps and the ubers.</summary>
    public const int OuterCrossing = 404;
    /// <summary>4-5: the only map with the uber NPCs.</summary>
    public const int UberMap = 405;
    /// <summary>4-6: the bosses' map, innermost of its system.</summary>
    public const int DeepMap = 406;
    /// <summary>The pirates' region in map codes (5-1 .. 5-6).</summary>
    public const int PirateRegion = 5;
    /// <summary>5-1, the pirates' outermost planet: its portal is the way in (from 4-1) and out.</summary>
    public const int PirateGate = 501;
    /// <summary>5-2, a pirate hunting map.</summary>
    public const int PirateNorth = 502;
    /// <summary>5-3, another one.</summary>
    public const int PirateSouth = 503;
    /// <summary>5-4, the outpost: a station without hangar, where ore is traded for energy.</summary>
    public const int PirateOutpost = 504;
    /// <summary>5-5, the crystal fields.</summary>
    public const int PirateFields = 505;
    /// <summary>5-6, the strongest pirates.</summary>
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

    // Where every map's towers are, as shares of its width and height: the same corners everywhere, so pilots learn them once.
    private static readonly Vector2 LeftTower = new(0.1f, 0.14f);
    private static readonly Vector2 RightTower = new(0.9f, 0.86f);

    /// <summary>The star systems next to each other: the outermost planets whose portals join them, both ways.</summary>
    private static readonly (int A, int B)[] SystemLinks =
    [
        .. Factions.All.Select(faction => (IdOf(RegionOf(faction), LastStartingTier), IdOf(RegionOf(faction), LastStartingTier + 1))),
        .. Factions.All.Select(faction => (IdOf(RegionOf(faction), LastStartingTier + 1), Crossing)),
        (Crossing, PirateGate),
    ];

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

    private static MapDefinition[] Build()
    {
        var maps = new List<MapDefinition>();
        foreach (var faction in Factions.All)
        {
            var region = RegionOf(faction);
            for (var number = 1; number <= FactionMaps; number++)
                maps.Add(new MapDefinition(IdOf(region, number), $"{region}-{number}", number == 1 ? faction : null,
                    HasStation: number is 1 or FactionMaps, PvpAllowed: true)
                {
                    Owner = faction,
                    Tier = number,
                });
        }
        foreach (var (id, tier) in new[]
                 {
                     (Crossing, 5), (MiningMap, 6), (RichMiningMap, 7), (OuterCrossing, 8), (UberMap, 9), (DeepMap, 10),
                 })
            maps.Add(new MapDefinition(id, $"4-{NumberOf(id)}", HomeOf: null, HasStation: false, PvpAllowed: true)
            {
                Tier = tier,
                Width = 2 * WorldConfig.DefaultMapWidth,
                Height = 2 * WorldConfig.DefaultMapHeight,
            });
        for (var id = PirateGate; id <= PirateLair; id++)
            maps.Add(new MapDefinition(id, $"{PirateRegion}-{NumberOf(id)}", HomeOf: null,
                HasStation: id == PirateOutpost, PvpAllowed: true)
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
                    HasStation: false, PvpAllowed: true)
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
        return maps.Select(map => map with { Towers = TowersOf(map), Portal = PortalOf(map) }).ToArray();
    }

    private static TowerDefinition[] TowersOf(MapDefinition map) =>
    [
        new(map.Id, TowerSide.Left, map.At(LeftTower)),
        new(map.Id, TowerSide.Right, map.At(RightTower)),
    ];

    /// <summary>How many portals lie between two maps (0: the same star system, a warp away).</summary>
    public static int PortalsBetween(int from, int to)
    {
        var (start, goal) = (StarSystemCatalog.Of(from), StarSystemCatalog.Of(to));
        var reached = new HashSet<StarSystemDefinition> { start };
        for (var steps = 0; ; steps++)
        {
            if (reached.Contains(goal)) return steps;
            var next = reached.SelectMany(system => Get(system.ExitPlanet).Portal!.Exits).Select(StarSystemCatalog.Of).ToList();
            reached.UnionWith(next);
        }
    }

    /// <summary>The portal in the middle of a system's outermost planet; null on every other map.</summary>
    private static PortalDefinition? PortalOf(MapDefinition map)
    {
        var exits = SystemLinks.Where(link => link.A == map.Id).Select(link => link.B)
            .Concat(SystemLinks.Where(link => link.B == map.Id).Select(link => link.A)).Order().ToArray();
        return exits.Length == 0 ? null : new PortalDefinition(map.Id, map.Center, exits);
    }
}
