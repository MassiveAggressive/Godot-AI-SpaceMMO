using System.Collections.Generic;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The true sizes of the stars, planets and moons and how far the moons circle from their planets, in kilometres: what
/// the star chart (<see cref="StarSystemMap"/>) draws them by, all to one scale. The planets' distances from their
/// stars are with their places on the chart. The values are made up but like real ones: rocky planets the size of Mars
/// to a little above the Earth's, ice giants like Uranus, gas giants from Saturn's size to somewhat above Jupiter's, and
/// moons where they could really stay in orbit.
/// </summary>
public static class StarSystemBodies
{
    /// <summary>The Earth's distance from the Sun.</summary>
    public const double KmPerAu = 149_597_870.7;
    public const double SunRadius = 695_700;

    /// <summary>In the order of <see cref="StarSystemCatalog.All"/>, in radii of the Sun.</summary>
    private static readonly double[] Stars = [1, 0.82, 1.35, 1.1, 1.6, 1.9, 1.2, 0.6];

    private static readonly Dictionary<int, double> Planets = new()
    {
        // Aurelia: after the Earth, Mars, Jupiter and Uranus; the volcanic 1-4 lies where Saturn would.
        [101] = 6371, [102] = 3390, [103] = 69_911, [104] = 5150, [105] = 25_362,
        [106] = 4900, [107] = 58_232, [108] = 62_500, [109] = 4600, [110] = 5900,
        [201] = 6780, [202] = 3900, [203] = 74_200, [204] = 5600, [205] = 24_622,
        [206] = 5300, [207] = 54_300, [208] = 66_800, [209] = 4250, [210] = 6050,
        [301] = 7150, [302] = 3050, [303] = 78_500, [304] = 6300, [305] = 27_100,
        [306] = 4300, [307] = 61_700, [308] = 59_400, [309] = 5050, [310] = 5600,
        [401] = 4700, [402] = 5700, [403] = 6900, [404] = 48_000, [405] = 71_500, [406] = 7400,
        [501] = 3700, [502] = 8300, [503] = 4100, [504] = 5400, [505] = 7000, [506] = 6200,
    };

    /// <summary>Each planet's moons from the innermost outward: radius, and distance between the two centres.</summary>
    private static readonly Dictionary<int, (double Radius, double Orbit)[]> Moons = new()
    {
        [101] = [(1737, 384_400), (690, 640_000)], // the first is the Moon
        [102] = [(320, 23_500), (210, 58_000)],
        [104] = [(890, 212_000)],
        [106] = [(1350, 196_000)],
        [108] = [(2410, 1_070_000)],
        [109] = [(410, 38_000), (240, 96_000)],
        [110] = [(1480, 312_000)],
        [203] = [(1820, 421_700), (2575, 1_222_000)],
        [204] = [(1120, 268_000)],
        [205] = [(1353, 354_800)],
        [208] = [(1560, 671_000), (2634, 1_254_000), (2210, 2_380_000)],
        [210] = [(530, 118_000), (1290, 262_000), (310, 489_000)],
        [301] = [(480, 121_000), (1650, 402_000), (270, 655_000)],
        [303] = [(2480, 1_398_000)],
        [304] = [(1040, 187_000)],
        [305] = [(788, 436_000)],
        [306] = [(690, 94_000), (1180, 243_000)],
        [307] = [(2575, 1_221_900)],
        [310] = [(1570, 338_000)],
        [402] = [(980, 164_000)],
        [403] = [(1210, 236_000), (560, 518_000)],
        [406] = [(740, 109_000), (1690, 298_000), (390, 571_000)],
        [502] = [(1060, 142_000), (1420, 331_000), (510, 604_000)],
        [503] = [(830, 127_000)],
        [504] = [(450, 83_000)],
        [506] = [(1260, 205_000)],
    };

    public static double RadiusOf(StarSystemDefinition system) => Stars[IndexOf(system)] * SunRadius;

    public static double RadiusOf(MapDefinition map) => map.IsMoon ? MoonOf(map).Radius : Planets[map.Id];

    /// <summary>How far a moon is from its planet.</summary>
    public static double OrbitOf(MapDefinition moon) => MoonOf(moon).Orbit;

    private static (double Radius, double Orbit) MoonOf(MapDefinition moon) => Moons[moon.Planet!.Value][moon.Id % 10 - 1];

    private static int IndexOf(StarSystemDefinition system)
    {
        for (var i = 0; i < StarSystemCatalog.All.Count; i++)
            if (StarSystemCatalog.All[i] == system) return i;
        return 0;
    }
}
