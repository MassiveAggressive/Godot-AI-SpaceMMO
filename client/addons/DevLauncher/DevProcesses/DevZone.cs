#if TOOLS
using System.Collections.Generic;
using System.Linq;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// One zone server process the panel runs: its kind in <c>.dev/processes.txt</c>, UDP port, maps (as passed to
/// <c>--maps</c>), log name and log and stop files in <c>.dev</c>.
/// </summary>
public sealed record DevZone(string Kind, int Port, string Maps, string Name, string LogFile, string StopFile)
{
    /// <summary>
    /// Two processes, so a jump to Ferrum (from the frontier) changes server while the other jumps stay inside A.
    /// </summary>
    public static readonly IReadOnlyList<DevZone> All =
    [
        new("server", NetConfig.DefaultZonePort, "1,2,4", "zone-a", "zone.log", "zone.stop"),
        new("server-b", NetConfig.DefaultZonePort + 1, "3", "zone-b", "zone-b.log", "zone-b.stop"),
    ];

    /// <summary>The names of its maps, for messages.</summary>
    public string MapNames => string.Join(", ",
        Maps.Split(',').Select(id => MapCatalog.Find(int.Parse(id))?.Name ?? id));
}
#endif
