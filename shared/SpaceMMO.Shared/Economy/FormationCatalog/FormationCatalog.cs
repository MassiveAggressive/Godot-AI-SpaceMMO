namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every drone formation. Formations only change how the drones fly around the ship (others see it too); they give no
/// bonus. The default one is every pilot's; the others are bought once and chosen from the quick bar. Client and
/// server read the same table.
/// </summary>
public static class FormationCatalog
{
    /// <summary>The places below were laid out on a grid of this many metres per unit.</summary>
    private const float Unit = 0.09f;

    private static readonly FormationStats Default = new("Standart", 0, Currency.Credits, []);

    // Places in grid units (x: to the right, y: forward), the right half only: each is mirrored to the left, places on
    // the centre line (x 0) stand alone. Drones that line up front to back share an x, side to side a y; rows and
    // columns are evenly spaced where the shape allows. Nothing comes within about 3.6 m sideways and 4.9 m
    // lengthwise of the centre: the hull is there.
    private static readonly Dictionary<FormationType, FormationStats> Formations = new()
    {
        [FormationType.Ring] = Make("Halka", 40_000, Currency.Credits, (32, 67), (62, 32), (92, -3), (62, -38), (32, -73)),
        [FormationType.Arrow] = Make("Ok Ucu", 40_000, Currency.Credits, (26, 67), (47, 32), (68, -3), (89, -38), (110, -73)),
        [FormationType.Wedge] = Make("Kama", 60_000, Currency.Credits,
            (0, 85), (35, 55), (70, 25), (105, -5), (0, -55), (35, -85)),
        [FormationType.Lance] = Make("Mızrak", 60_000, Currency.Credits, (67, 65), (67, 28), (67, -9), (67, -46), (67, -83)),
        [FormationType.Diamond] = Make("Elmas", 90_000, Currency.Credits,
            (0, 75), (62, 35), (106, -5), (62, -5), (62, -45), (0, -85)),
        [FormationType.Star] = Make("Yıldız", 90_000, Currency.Credits,
            (67, 73), (45, 50), (91, -23), (59, -23), (0, -68), (0, -98)),
        [FormationType.DoubleArrow] = Make("Çift Ok", 140_000, Currency.Credits,
            (85, 30), (62, -8), (108, -8), (39, -46), (131, -46)),
        [FormationType.Pincer] = Make("Kıskaç", 140_000, Currency.Credits, (96, 67), (96, 22), (96, -23), (58, -23), (58, -68)),
        [FormationType.Crab] = Make("Yengeç", 200_000, Currency.Credits, (54, 96), (85, 60), (54, 24), (85, -12), (54, -48)),
        [FormationType.Moth] = Make("Güve", 200_000, Currency.Credits, (88, 68), (118, 30), (62, 30), (31, -58), (62, -88)),
        [FormationType.Bat] = Make("Yarasa", 5_000, Currency.Eter, (79, 82), (22, 58), (117, 22), (35, -56), (56, -84)),
        [FormationType.Heart] = Make("Kalp", 5_000, Currency.Eter,
            (46, 70), (0, 58), (96, 32), (69, -10), (46, -48), (0, -88)),
        [FormationType.Wall] = Make("Kalkan Duvarı", 8_000, Currency.Eter, (24, 85), (72, 85), (120, 85), (48, 55), (96, 55)),
    };

    /// <summary>The formations the shop sells, in shop order (the default is not sold).</summary>
    public static readonly IReadOnlyList<FormationType> ForSale =
    [
        FormationType.Ring, FormationType.Arrow, FormationType.Wedge, FormationType.Lance, FormationType.Diamond,
        FormationType.Star, FormationType.DoubleArrow, FormationType.Pincer, FormationType.Crab, FormationType.Moth,
        FormationType.Bat, FormationType.Heart, FormationType.Wall,
    ];

    /// <summary>The default and every formation for sale.</summary>
    public static readonly IReadOnlyList<FormationType> All = [FormationType.Default, .. ForSale];

    public static bool IsKnown(FormationType type) => type == FormationType.Default || Formations.ContainsKey(type);

    public static FormationStats Get(FormationType type) =>
        type == FormationType.Default ? Default
        : Formations.TryGetValue(type, out var stats) ? stats
        : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown formation.");

    /// <summary>
    /// The places of <paramref name="count"/> drones in <paramref name="type"/> (not the default): the most symmetric
    /// choice, so a formation looks whole with fewer drones too. Places are paired with their mirror image; the pairs
    /// nearest the ship go first. An odd count also takes one place on the centre line (the nearest), and when the
    /// pairs run out the remaining centre places follow. More drones than places stack up behind the last one.
    /// </summary>
    public static (float X, float Y)[] Places(FormationType type, int count)
    {
        var all = Get(type).Places;
        if (count <= 0 || all.Length == 0) return [];
        var (pairs, singles) = Split(all);
        var result = new List<(float X, float Y)>(count);
        var single = 0;
        if (count % 2 == 1 && singles.Count > 0) result.Add(singles[single++]);
        foreach (var (left, right) in pairs)
        {
            if (result.Count >= count) break;
            result.Add(left);
            if (result.Count < count) result.Add(right);
        }
        while (result.Count < count && single < singles.Count) result.Add(singles[single++]);
        for (var extra = 1; result.Count < count; extra++)
            result.Add((0f, all.Min(place => place.Y) - 2f * extra));
        return result.ToArray();
    }

    /// <summary>Places paired with their mirror images (left first) and those on the centre line, each nearest first.</summary>
    private static (List<((float X, float Y), (float X, float Y))> Pairs, List<(float X, float Y)> Singles) Split(
        (float X, float Y)[] places)
    {
        const float centre = 0.5f;   // metres from the centre line that still count as on it
        const float mirror = 1.2f;   // metres two places may differ and still mirror each other
        var used = new bool[places.Length];
        var pairs = new List<((float X, float Y), (float X, float Y))>();
        var singles = new List<(float X, float Y)>();
        for (var i = 0; i < places.Length; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var a = places[i];
            if (MathF.Abs(a.X) <= centre)
            {
                singles.Add((0f, a.Y));
                continue;
            }
            var best = -1;
            var bestError = mirror;
            for (var j = 0; j < places.Length; j++)
            {
                if (used[j] || MathF.Sign(places[j].X) == MathF.Sign(a.X)) continue;
                var error = MathF.Abs(places[j].X + a.X) + MathF.Abs(places[j].Y - a.Y);
                if (error > bestError) continue;
                best = j;
                bestError = error;
            }
            if (best < 0)
            {
                singles.Add(a);
                continue;
            }
            used[best] = true;
            // Evened out into an exact mirror image.
            var b = places[best];
            var x = (MathF.Abs(a.X) + MathF.Abs(b.X)) / 2f;
            var y = (a.Y + b.Y) / 2f;
            pairs.Add(((-x, y), (x, y)));
        }
        pairs.Sort((p, q) => Distance(p.Item1).CompareTo(Distance(q.Item1)));
        singles.Sort((p, q) => Distance(p).CompareTo(Distance(q)));
        return (pairs, singles);
    }

    private static float Distance((float X, float Y) place) => place.X * place.X + place.Y * place.Y;

    private static FormationStats Make(string name, long price, Currency currency, params (float X, float Y)[] right)
    {
        var places = new List<(float X, float Y)>();
        foreach (var (x, y) in right)
        {
            if (x != 0) places.Add((-x * Unit, y * Unit));
            places.Add((x * Unit, y * Unit));
        }
        return new FormationStats(name, price, currency, places.ToArray());
    }
}
