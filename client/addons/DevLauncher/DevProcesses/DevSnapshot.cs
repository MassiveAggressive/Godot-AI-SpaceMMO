#if TOOLS
using System.Collections.Generic;
using System.Linq;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// A server at one moment: whether its port is open and, if it was started from here, its process. An open port
/// without a process is a server started elsewhere.
/// </summary>
public sealed record DevServer(string Kind, bool Open, DevProcess? Own);

/// <summary>The state the "Sunucu" screen shows, taken by <see cref="DevProcesses.TakeSnapshot"/>.</summary>
public sealed record DevSnapshot(
    IReadOnlyList<DevServer> Servers, bool DatabaseOpen, bool Building, bool Stopping, IReadOnlyList<DevProcess> Processes)
{
    public bool HasOwnServer => Servers.Any(server => server.Own is not null);

    public bool AllOpen => Servers.All(server => server.Open);
}
#endif
