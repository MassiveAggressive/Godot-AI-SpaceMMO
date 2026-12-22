using SpaceMMO.Shared.Progression;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Measures how fast a pilot's skills learn, for balancing: compares their XP with what it was and tells it per hour,
/// for the server's log. Free XP put in counts too.
/// </summary>
internal sealed class SkillMeter
{
    public const long ReportEveryMs = 3600_000;
    /// <summary>Less time than this says little: not reported.</summary>
    private const long LeastMs = 300_000;

    private Dictionary<SkillType, double> _before = new();
    private long _sinceMs = -1;

    public void Start(SkillState skills, long nowMs)
    {
        _before = new Dictionary<SkillType, double>(skills.Xp);
        _sinceMs = nowMs;
    }

    public bool IsDue(long nowMs) => _sinceMs >= 0 && nowMs - _sinceMs >= ReportEveryMs;

    /// <summary>What was learnt per hour since the start ("Lazer 1234, Kalkan 56"), null if too little time or nothing; starts again.</summary>
    public string? Report(SkillState skills, long nowMs)
    {
        var hours = (nowMs - _sinceMs) / 3600_000.0;
        var enough = _sinceMs >= 0 && nowMs - _sinceMs >= LeastMs;
        var learnt = enough
            ? skills.Xp.Select(pair => (pair.Key, PerHour: (pair.Value - _before.GetValueOrDefault(pair.Key)) / hours))
                .Where(entry => entry.PerHour >= 1).OrderByDescending(entry => entry.PerHour)
                .Select(entry => $"{SkillCatalog.Get(entry.Key).Name} {entry.PerHour:0}").ToList()
            : [];
        Start(skills, nowMs);
        return learnt.Count == 0 ? null : string.Join(", ", learnt);
    }
}
