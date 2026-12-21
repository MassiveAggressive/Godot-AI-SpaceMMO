namespace SpaceMMO.ZoneServer;

/// <summary>
/// Outcome of <see cref="PilotStore.Load"/>: <see cref="Pilot"/> is set only when it was found and this server now
/// holds its online row. <see cref="BusyOn"/> names the live server that holds it instead (nothing was loaded).
/// <see cref="Refusal"/>: the pilot was found but must not be played here (its hangar was saved by a newer version);
/// the message tells the player why.
/// </summary>
public sealed record PilotLoadResult(PilotRecord? Pilot, bool Failed, string? BusyOn = null, string? Refusal = null)
{
    public static PilotLoadResult Error { get; } = new(null, true);
    public static PilotLoadResult NotFound { get; } = new(null, false);
}
