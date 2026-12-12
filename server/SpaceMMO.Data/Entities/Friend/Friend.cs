namespace SpaceMMO.Data;

/// <summary>One line of a pilot's friends list: <see cref="PilotId"/> follows <see cref="FriendId"/> (one way).</summary>
public sealed class Friend
{
    public long PilotId { get; set; }
    public long FriendId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
