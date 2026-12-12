namespace SpaceMMO.Data;

/// <summary>A pilot's place in a group. A pilot is in at most one group (the key is the pilot).</summary>
public sealed class GroupMember
{
    public long PilotId { get; set; }
    public long GroupId { get; set; }

    /// <summary>The longest-serving member becomes leader when the leader leaves.</summary>
    public DateTimeOffset JoinedAt { get; set; }
}
