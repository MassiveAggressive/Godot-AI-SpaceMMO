using SpaceMMO.Shared.Social;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Result of a social command run in the database (<see cref="SocialService"/>). <see cref="Error"/> is shown to
/// the player who asked when it failed. On success the pilots in <see cref="Affected"/> get their social state
/// reloaded, and <see cref="Announce"/>, if any, is told to them as a system message. Invitations name their
/// <see cref="Target"/> (and, for clans, the clan).
/// </summary>
public sealed record SocialOutcome(string? Error, IReadOnlyList<long> Affected)
{
    public string? Announce { get; init; }
    public long Target { get; init; }
    public string TargetName { get; init; } = "";
    public long ClanId { get; init; }
    public string ClanName { get; init; } = "";

    /// <summary>Feedback for the player who asked, even on success ("invitation sent").</summary>
    public string? Feedback { get; init; }

    public bool Ok => Error is null;

    public static SocialOutcome Fail(string error) => new(error, Array.Empty<long>());
    public static SocialOutcome Done(params long[] affected) => new(null, affected);
}
