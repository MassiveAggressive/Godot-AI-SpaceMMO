namespace SpaceMMO.Shared.Industry;

/// <summary>
/// Researching and copying blueprints, to be balanced here. Everything is measured in builds: how many times the
/// product's own building time (and fee) it takes. All the levels of a blueprint together are about 70 builds: some 3 days for the
/// strongest laser, some 3 weeks for the Admiral.
/// </summary>
public static class ResearchCatalog
{
    public const int MaxLevel = 10;
    /// <summary>What each level saves (percent).</summary>
    public const int MaterialPercent = 1;
    public const int TimePercent = 2;

    /// <summary>Level n takes n times this many builds.</summary>
    private const double MaterialBuilds = 0.8;
    private const double TimeBuilds = 0.48;

    /// <summary>Copying takes this share of building what the copy is good for.</summary>
    private const double CopyBuilds = 0.5;

    /// <summary>The most runs of one copy, copies in one job, and copies a pilot has.</summary>
    public const int MaxCopyRuns = 10;
    public const int MaxCopiesAtOnce = 10;
    public const int MaxCopies = 100;

    /// <summary>The builds that raising a blueprint from <paramref name="from"/> by <paramref name="levels"/> takes.</summary>
    public static double Builds(JobKind research, int from, int levels) =>
        (research == JobKind.ResearchTime ? TimeBuilds : MaterialBuilds) * levels * (2 * from + levels + 1) / 2.0;

    /// <summary>The builds that <paramref name="copies"/> copies of <paramref name="runs"/> runs each take.</summary>
    public static double BuildsOfCopies(int runs, int copies) => CopyBuilds * runs * copies;
}
