using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.UI;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// A hundred made-up star systems of one planet each, to see the star chart (<see cref="StarSystemMap"/>) crowded. For
/// testing only (docs/TEST-NOTLARI.md): they are nowhere but on the chart, no server knows them and nothing can go there.
/// They are random but the same every time.
/// </summary>
public static class TestStarSystems
{
    public const int Count = 100;
    /// <summary>The planets' ids count from here, far above those of real maps.</summary>
    private const int FirstPlanet = 900_001;
    /// <summary>How near two stars, and a star and a link of others, may be.</summary>
    private const float StarGap = 300f, LinkGap = 120f;
    /// <summary>The most links of a system, and the share of the links that may be added beyond those that join everything.</summary>
    private const int MostLinks = 4;
    private const double ExtraLinks = 0.35;

    private static readonly string[] Starts = ["Al", "Bel", "Cor", "Dra", "El", "Fen", "Gal", "Hes", "Ish", "Jor", "Kal", "Lyr", "Mor", "Nar", "Or", "Per", "Rha", "Sel", "Tar", "Ul", "Vel", "Xan", "Yil", "Zer"];
    private static readonly string[] Middles = ["a", "e", "i", "o", "u", "ari", "ane", "ido", "ora", "umi"];
    private static readonly string[] Ends = ["dan", "kis", "lon", "mir", "nor", "ra", "ris", "tha", "von", "x"];
    private static readonly Color[] Lights = [new("9fc3ff"), new("dfe9ff"), new("fff6e0"), new("ffe19a"), new("ffb26b"), new("ff7a55")];

    /// <summary>The systems, among and around the real ones, whose places and links are given.</summary>
    public static List<TestStarSystem> Create(IReadOnlyList<Vector2> stars, IReadOnlyList<(int From, int To)> links)
    {
        var random = new Random(2026);
        var middle = stars.Aggregate((a, b) => a + b) / stars.Count;
        var places = stars.ToList();
        var names = new HashSet<string>();
        var systems = new List<TestStarSystem>();
        while (systems.Count < Count)
        {
            var angle = random.NextSingle() * Mathf.Tau;
            var place = middle + new Vector2(Mathf.Cos(angle) * 3100f, Mathf.Sin(angle) * 1900f) * Mathf.Sqrt(random.NextSingle());
            if (places.Any(other => other.DistanceTo(place) < StarGap)) continue;
            if (links.Any(link => Geometry2D.GetClosestPointToSegment(place, stars[link.From], stars[link.To]).DistanceTo(place) < LinkGap)) continue;
            string name;
            do name = Pick(random, Starts) + Pick(random, Middles) + Pick(random, Ends);
            while (!names.Add(name));
            places.Add(place);
            systems.Add(System(random, name, FirstPlanet + systems.Count, place));
        }
        return systems;
    }

    /// <summary>The links that join every place to the others (by their numbers in the list), short ones that do not cross; <paramref name="links"/>
    /// are there already and not among them.</summary>
    public static List<(int From, int To)> Link(IReadOnlyList<Vector2> places, IReadOnlyList<(int From, int To)> links)
    {
        var random = new Random(2026);
        var all = links.ToList();
        var group = Enumerable.Range(0, places.Count).ToArray();
        foreach (var (from, to) in links) Join(from, to);
        var pairs = (from a in Enumerable.Range(0, places.Count)
            from b in Enumerable.Range(a + 1, places.Count - a - 1)
            orderby places[a].DistanceSquaredTo(places[b])
            select (From: a, To: b)).ToList();
        foreach (var (from, to) in pairs)
        {
            if (group[from] == group[to] || !IsFree(from, to)) continue;
            all.Add((from, to));
            Join(from, to);
        }
        foreach (var (from, to) in pairs.Where(pair => places[pair.From].DistanceTo(places[pair.To]) < StarGap * 1.8f))
            if (!all.Contains((from, to)) && !all.Contains((to, from)) && LinksOf(from) < MostLinks && LinksOf(to) < MostLinks
                && IsFree(from, to) && random.NextDouble() < ExtraLinks)
                all.Add((from, to));
        return all.Skip(links.Count).ToList();

        int LinksOf(int place) => all.Count(link => link.From == place || link.To == place);

        void Join(int from, int to)
        {
            var (kept, gone) = (group[from], group[to]);
            for (var i = 0; i < group.Length; i++)
                if (group[i] == gone) group[i] = kept;
        }

        // Crosses no other link and passes no star closely.
        bool IsFree(int from, int to) =>
            all.All(link => link.From == from || link.From == to || link.To == from || link.To == to
                || Geometry2D.SegmentIntersectsSegment(places[from], places[to], places[link.From], places[link.To]).VariantType == Variant.Type.Nil)
            && Enumerable.Range(0, places.Count).All(i => i == from || i == to
                || Geometry2D.GetClosestPointToSegment(places[i], places[from], places[to]).DistanceTo(places[i]) >= LinkGap * 0.6f);
    }

    private static TestStarSystem System(Random random, string name, int planetId, Vector2 place)
    {
        var planet = new MapDefinition(planetId, $"T-{planetId - FirstPlanet + 1}", null, false, true);
        // Like real ones: rock near the star, gas and ice farther out.
        var au = MathF.Round(0.4f * MathF.Pow(50f, random.NextSingle()), 2);
        var (kind, radius, colors) = au switch
        {
            < 0.7f => (StarSurface.Lava, Between(random, 2500, 7000), new[] { "d1502a", "6b4a3c" }),
            < 1.4f when random.NextSingle() < 0.4f => (StarSurface.Earth, Between(random, 5200, 7800), ["2f6fb8", "2f8f8a"]),
            < 3f => (StarSurface.Rock, Between(random, 2400, 7500), ["b8512f", "a08c67", "c79a48", "8a8f9a"]),
            < 16f when random.NextSingle() < 0.8f => (StarSurface.Gas, Between(random, 24_000, 78_000), ["d3a56e", "5568b8", "67c3d8", "cbb482", "c04bb0"]),
            _ => (StarSurface.Ice, Between(random, 2300, 6500), ["cfe2ec", "9a6fd0"]),
        };
        var color = new Color(Pick(random, colors));
        Color? ring = kind == StarSurface.Gas && random.NextSingle() < 0.35f ? color.Lightened(0.3f) : null;
        return new TestStarSystem(new StarSystemDefinition(name, null, [planetId]), place, Pick(random, Lights),
            Between(random, 0.4, 2.2) * StarSystemBodies.SunRadius, planet, au, random.NextSingle() * 360f, radius, kind, color, ring);
    }

    private static T Pick<T>(Random random, T[] from) => from[random.Next(from.Length)];

    private static double Between(Random random, double least, double most) => least + (most - least) * random.NextDouble();
}
