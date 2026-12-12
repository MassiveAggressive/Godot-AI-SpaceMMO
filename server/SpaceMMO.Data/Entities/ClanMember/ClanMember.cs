using SpaceMMO.Shared.Social;

namespace SpaceMMO.Data;

/// <summary>A pilot's place in a clan. A pilot is in at most one clan (the key is the pilot).</summary>
public sealed class ClanMember
{
    public long PilotId { get; set; }
    public long ClanId { get; set; }
    public ClanRole Role { get; set; }

    /// <summary>The longest-serving member becomes leader when the leader leaves.</summary>
    public DateTimeOffset JoinedAt { get; set; }
}
