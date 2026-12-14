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
    /// <summary>No place is nearer the ship's centre than this (metres), so no drone overlaps the hull.</summary>
    private const float MinDistance = 6f;

    private static readonly FormationStats Default = new("Standart", 0, Currency.Credits, []);

    private static readonly Dictionary<FormationType, FormationStats> Formations = new()
    {
        [FormationType.Ring] = Make("Halka", 40_000, Currency.Credits,
            (-32, 67), (35, 67), (-62, 32), (65, 32), (-92, -3), (93, -3), (-62, -38), (65, -38), (-32, -73), (35, -73)),
        [FormationType.Arrow] = Make("Ok Ucu", 40_000, Currency.Credits,
            (-25, 67), (27, 67), (-45, 32), (47, 32), (-65, -3), (70, -3), (-88, -38), (90, -38), (-110, -73), (110, -73)),
        [FormationType.Wedge] = Make("Kama", 60_000, Currency.Credits,
            (0, 75), (-35, 45), (37, 45), (-70, 13), (72, 13), (-105, -17), (107, -17), (0, -57), (-30, -85), (35, -85)),
        [FormationType.Lance] = Make("Mızrak", 60_000, Currency.Credits,
            (-67, 65), (67, 65), (-67, 28), (67, 28), (-67, -8), (67, -8), (-67, -45), (67, -45), (-67, -82), (67, -82)),
        [FormationType.Diamond] = Make("Elmas", 90_000, Currency.Credits,
            (0, 73), (-60, 35), (65, 35), (-104, -5), (-60, -5), (65, -5), (108, -5), (-60, -47), (65, -47), (0, -83)),
        [FormationType.Star] = Make("Yıldız", 90_000, Currency.Credits,
            (-65, 73), (69, 73), (-43, 47), (47, 47), (-89, -23), (-57, -23), (61, -23), (93, -23), (0, -68), (0, -98)),
        [FormationType.DoubleArrow] = Make("Çift Ok", 140_000, Currency.Credits,
            (-83, 32), (87, 32), (-105, -10), (-60, -10), (65, -10), (110, -10), (-130, -45), (-37, -45), (40, -45), (133, -45)),
        [FormationType.Pincer] = Make("Kıskaç", 140_000, Currency.Credits,
            (-95, 67), (97, 67), (-95, 20), (97, 20), (-95, -23), (-58, -23), (59, -23), (97, -23), (-58, -68), (57, -68)),
        [FormationType.Crab] = Make("Yengeç", 200_000, Currency.Credits,
            (-60, 97), (63, 97), (-83, 60), (87, 60), (-55, 25), (57, 25), (-83, -13), (87, -13), (-45, -48), (45, -48)),
        [FormationType.Moth] = Make("Güve", 200_000, Currency.Credits,
            (-88, 68), (88, 68), (-118, 30), (-62, 30), (60, 30), (117, 30), (-30, -50), (33, -50), (-60, -80), (67, -80)),
        [FormationType.Bat] = Make("Yarasa", 5_000, Currency.Eter,
            (-75, 82), (83, 82), (-20, 52), (25, 52), (-115, 22), (120, 22), (-33, -50), (37, -50), (-55, -78), (58, -78)),
        [FormationType.Heart] = Make("Kalp", 5_000, Currency.Eter,
            (-45, 70), (50, 70), (0, 58), (-95, 32), (97, 32), (-68, -10), (70, -10), (-43, -48), (45, -48), (0, -88)),
        [FormationType.Wall] = Make("Kalkan Duvarı", 8_000, Currency.Eter,
            (-117, 85), (-70, 85), (-23, 85), (25, 85), (75, 85), (123, 85), (-95, 55), (-47, 55), (47, 55), (97, 55)),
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
            // Evened out into an exact mirror image (the grid was laid out by eye).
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

    private static FormationStats Make(string name, long price, Currency currency, params (int X, int Y)[] grid) =>
        new(name, price, currency, grid.Select(p => Clear(p.X * Unit, p.Y * Unit)).ToArray());

    /// <summary>A place pushed straight out from the ship to <see cref="MinDistance"/> if it is nearer.</summary>
    private static (float X, float Y) Clear(float x, float y)
    {
        var distance = MathF.Sqrt(x * x + y * y);
        if (distance >= MinDistance || distance == 0) return (x, y);
        var push = MinDistance / distance;
        return (x * push, y * push);
    }
}
