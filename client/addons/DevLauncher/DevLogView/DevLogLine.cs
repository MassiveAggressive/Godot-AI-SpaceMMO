#if TOOLS
using System.Text.RegularExpressions;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>Who wrote a line of the screen's log. The numbers are the order of the filter's list.</summary>
public enum DevLogSource
{
    Panel,
    Zone,
    Api,
    Bots,
    Benchmark,
}

/// <summary>A line of the screen's log: who wrote it, and whether it is a warning or an error, or a periodic report.</summary>
public readonly partial record struct DevLogLine(DevLogSource Source, string Text, bool Problem)
{
    /// <summary>The servers' and the bots' reports every 10 seconds, which would bury everything else in a long session.</summary>
    public bool IsReport => Source switch
    {
        DevLogSource.Zone => ZoneStats.IsStatsLine(Text),
        DevLogSource.Bots => Text.Contains(" in game ("),
        _ => false,
    };

    /// <summary>
    /// Reads a line as its program wrote it. One without a beginning of its own (a stack trace, a compiler error)
    /// belongs to the line before it, whose problem it shares.
    /// </summary>
    public static DevLogLine Read(DevLogSource source, string text, bool previousProblem) =>
        new(source, text, Beginning().IsMatch(text) ? Trouble().IsMatch(text) : previousProblem);

    [GeneratedRegex(@"^(\d\d:\d\d:\d\d|\[)")]
    private static partial Regex Beginning();

    [GeneratedRegex(@"^[\d:.]+ \[(API |Panel )?(WRN|ERR|CRT|HATA)\]")]
    private static partial Regex Trouble();
}
#endif
