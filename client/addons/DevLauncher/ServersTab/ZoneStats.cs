#if TOOLS
using System;
using System.Text.RegularExpressions;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// What a zone server reports every 10 seconds while someone is online (<c>ServerStats</c> of the server), read from
/// its log line.
/// </summary>
public sealed partial record ZoneStats(string Online, string TickAverage, string TickMax, string Cpu, string Memory)
{
    /// <summary>Reports come every 10 s, and stop when the last player leaves.</summary>
    private const long ValidMs = 25_000;

    private readonly long _readMs = Environment.TickCount64;

    public bool IsCurrent => Environment.TickCount64 - _readMs < ValidMs;

    public static bool IsStatsLine(string line) => line.Contains("] Stats: ");

    /// <summary>The last report in the text, or null if there is none.</summary>
    public static ZoneStats? LastIn(string text)
    {
        var matches = Line().Matches(text);
        if (matches.Count == 0) return null;
        var g = matches[^1].Groups;
        return new ZoneStats(g[1].Value, g[2].Value, g[3].Value, g[4].Value, g[5].Value);
    }

    [GeneratedRegex(@"Stats: (\d+) online.*?tick ([\d.,]+) ms avg.*?, ([\d.,]+) ms max \| CPU (\d+)% \| memory (\d+) MB")]
    private static partial Regex Line();
}
#endif
