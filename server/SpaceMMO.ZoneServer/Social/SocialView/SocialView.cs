using SpaceMMO.Shared.Social;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pilot's social standing as the zone server keeps it: the <see cref="State"/> sent to its client, plus the
/// pilot ids behind its group and clan (who gets its group and clan chat).
/// </summary>
public sealed record SocialView(SocialState State, long GroupId, IReadOnlyList<long> GroupPilots, long ClanId,
    IReadOnlyList<long> ClanPilots)
{
    public static SocialView Empty { get; } = new(new SocialState(), 0, Array.Empty<long>(), 0, Array.Empty<long>());
}
