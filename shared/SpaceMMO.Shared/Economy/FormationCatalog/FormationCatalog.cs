namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every drone formation. Formations only change how the drones fly around the ship (others see it too); they give no
/// bonus. The default one is every pilot's; the others are bought once and chosen from the quick bar. Client and
/// server read the same table.
/// </summary>
public static class FormationCatalog
{
    /// <summary>
    /// Metres between neighbouring cells of the grid every formation is laid out on, so drones line up front to back
    /// and side to side at equal distances.
    /// </summary>
    public const float Cell = 3.2f;

    private static readonly FormationStats Default = new("Standart", 0, Currency.Credits, []);

    // Places in grid cells (column: to the right, row: forward), the right half only: each is mirrored to the left,
    // places on the centre line (column 0) stand alone. Cells within one of the ship (|column| and |row| at most 1)
    // stay empty: the hull is there.
    private static readonly Dictionary<FormationType, FormationStats> Formations = new()
    {
        [FormationType.Ring] = Make("Halka", 40_000, Currency.Credits, (1, 2), (2, 1), (3, 0), (2, -1), (1, -2)),
        [FormationType.Arrow] = Make("Ok Ucu", 40_000, Currency.Credits, (1, 2), (2, 1), (3, 0), (4, -1), (5, -2)),
        [FormationType.Wedge] = Make("Kama", 60_000, Currency.Credits,
            (0, 3), (1, 2), (2, 1), (3, 0), (0, -2), (1, -3)),
        [FormationType.Lance] = Make("Mızrak", 60_000, Currency.Credits, (2, 2), (2, 1), (2, 0), (2, -1), (2, -2)),
        [FormationType.Diamond] = Make("Elmas", 90_000, Currency.Credits,
            (0, 3), (2, 1), (2, 0), (3, 0), (2, -1), (0, -3)),
        [FormationType.Star] = Make("Yıldız", 90_000, Currency.Credits,
            (2, 3), (1, 2), (3, -1), (2, -1), (0, -2), (0, -3)),
        [FormationType.DoubleArrow] = Make("Çift Ok", 140_000, Currency.Credits, (3, 0), (2, -1), (4, -1), (1, -2), (5, -2)),
        [FormationType.Pincer] = Make("Kıskaç", 140_000, Currency.Credits, (3, 1), (3, 0), (3, -1), (2, -1), (2, -2)),
        [FormationType.Crab] = Make("Yengeç", 200_000, Currency.Credits, (2, 3), (3, 2), (2, 1), (3, 0), (2, -1)),
        [FormationType.Moth] = Make("Güve", 200_000, Currency.Credits, (3, 2), (4, 1), (2, 1), (1, -2), (2, -3)),
        [FormationType.Bat] = Make("Yarasa", 5_000, Currency.Eter, (3, 3), (1, 2), (4, 1), (1, -2), (2, -3)),
        [FormationType.Heart] = Make("Kalp", 5_000, Currency.Eter,
            (0, 2), (1, 3), (3, 2), (3, 0), (2, -2), (0, -3)),
        [FormationType.Wall] = Make("Kalkan Duvarı", 8_000, Currency.Eter,
            (0.5f, 3), (1.5f, 3), (2.5f, 3), (1.5f, 2), (2.5f, 2)),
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

    private static FormationStats Make(string name, long price, Currency currency, params (float Column, float Row)[] right)
    {
        var places = new List<(float X, float Y)>();
        foreach (var (column, row) in right)
        {
            if (column != 0) places.Add((-column * Cell, row * Cell));
            places.Add((column * Cell, row * Cell));
        }
        return new FormationStats(name, price, currency, places.ToArray());
    }
}
