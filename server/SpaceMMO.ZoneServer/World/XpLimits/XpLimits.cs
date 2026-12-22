namespace SpaceMMO.ZoneServer;

/// <summary>
/// What a pilot already earned within the hour from sources that count only so much (one enemy player, one gate): an
/// hour starts with the first XP from a source. Goes along to other maps (<see cref="ShipCarry"/>), not past a logout.
/// </summary>
public sealed class XpLimits
{
    public const long WindowMs = 3600_000;

    private readonly Dictionary<string, XpLimit> _limits = new();

    /// <summary>The part of <paramref name="amount"/> that still counts from <paramref name="source"/>, at most <paramref name="most"/> an hour.</summary>
    public double Take(string source, double amount, double most, long nowMs)
    {
        var limit = _limits.TryGetValue(source, out var known) && nowMs < known.EndsMs ? known : new XpLimit(0, nowMs + WindowMs);
        var counted = Math.Clamp(most - limit.Used, 0, amount);
        _limits[source] = limit with { Used = limit.Used + counted };
        return counted;
    }

    /// <summary>The hours still running.</summary>
    public IEnumerable<(string Source, XpLimit Limit)> Running(long nowMs) =>
        _limits.Where(pair => nowMs < pair.Value.EndsMs).Select(pair => (pair.Key, pair.Value));

    public void Set(string source, XpLimit limit) => _limits[source] = limit;
}
