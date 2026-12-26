#if TOOLS
using System.Collections.Generic;
using System.Linq;
using SpaceMMO.Shared.Gameplay;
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
    /// Two processes: B runs Kestrel's maps (3-1 .. 3-10), A all the others, so a jump between 4-1 and 3-6
    /// changes server while the other jumps stay inside one.
    /// </summary>
    public static readonly IReadOnlyList<DevZone> All =
    [
        new("server", NetConfig.DefaultZonePort, MapsWhere(owner => owner != Faction.Kestrel), "zone-a", "zone.log",
            "zone.stop"),
        new("server-b", NetConfig.DefaultZonePort + 1, MapsWhere(owner => owner == Faction.Kestrel), "zone-b",
            "zone-b.log", "zone-b.stop"),
    ];

    /// <summary>The names of its maps, for the servers' table.</summary>
    public string MapNames => string.Join(", ",
        Maps.Split(',').Select(id => MapCatalog.Find(int.Parse(id))?.Name ?? id));

    private static string MapsWhere(System.Func<Faction?, bool> owner) =>
        string.Join(",", MapCatalog.All.Where(map => owner(map.Owner)).Select(map => map.Id));
}
#endif
