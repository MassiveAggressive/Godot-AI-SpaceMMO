namespace SpaceMMO.ZoneServer;

/// <summary>Outcome of <see cref="PilotStore.Load"/>: <see cref="Pilot"/> is set only when it was found.</summary>
public sealed record PilotLoadResult(PilotRecord? Pilot, bool Failed)
{
    public static PilotLoadResult Error { get; } = new(null, true);
    public static PilotLoadResult NotFound { get; } = new(null, false);
}
