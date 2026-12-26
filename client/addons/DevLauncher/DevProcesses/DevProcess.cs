#if TOOLS
using System;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// A process started from the "Sunucu" screen: a line of <c>.dev/processes.txt</c> and, for a running one, when it
/// started.
/// </summary>
public sealed record DevProcess(string Kind, int Pid, string Name, DateTime Started = default)
{
    /// <summary>A player's window, a test player or a process of load-test bots.</summary>
    public bool IsPlayer => Kind is DevProcesses.WindowKind or DevProcesses.TestPlayerKind or DevProcesses.BotsKind;
}
#endif
