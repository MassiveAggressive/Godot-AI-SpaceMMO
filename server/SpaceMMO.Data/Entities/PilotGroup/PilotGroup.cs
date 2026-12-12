namespace SpaceMMO.Data;

/// <summary>
/// A group of online pilots playing together (at most six, one faction). Groups do not outlive their members'
/// sessions: logging out leaves the group, and a group left with one member is deleted. Kept in the database only
/// because its members may play on different zone servers.
/// </summary>
public sealed class PilotGroup
{
    public long Id { get; set; }
    public long LeaderPilotId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
