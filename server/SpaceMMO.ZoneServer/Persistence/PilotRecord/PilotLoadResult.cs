namespace SpaceMMO.ZoneServer;

/// <summary>
/// Outcome of <see cref="PilotStore.Load"/>: <see cref="Pilot"/> is set only when it was found and this server now
/// holds its online row. <see cref="BusyOn"/> names the live server that holds it instead (nothing was loaded).
/// </summary>
public sealed record PilotLoadResult(PilotRecord? Pilot, bool Failed, string? BusyOn = null)
{
    public static PilotLoadResult Error { get; } = new(null, true);
    public static PilotLoadResult NotFound { get; } = new(null, false);
}
