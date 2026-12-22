using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A saved hangar as read by <see cref="HangarJson.Load"/>. <see cref="State"/> is null when the hangar was written by
/// a newer save format than this server knows (<see cref="SavedVersion"/> above <see cref="HangarState.CurrentSchemaVersion"/>):
/// the pilot must not be played here, or saving would drop what this server does not know. <see cref="Losses"/> lists
/// what reading it dropped (unknown fields, entries that normalizing threw away): the saved hangar is copied to the
/// history before the pilot plays. <see cref="Reset"/>: it was older than <see cref="HangarState.OldestKeptVersion"/> and the
/// pilot starts over (the old one is copied too).
/// </summary>
public sealed record HangarLoad(HangarState? State, int SavedVersion, IReadOnlyList<string> Losses, bool Reset = false)
{
    public bool TooNew => State is null;
}
