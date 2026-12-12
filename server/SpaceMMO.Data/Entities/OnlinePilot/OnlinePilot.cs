namespace SpaceMMO.Data;

/// <summary>
/// A pilot that is in the game right now, and the zone server it plays on. The zone server writes the row before
/// loading the pilot, keeps <see cref="HeartbeatAt"/> fresh and deletes the row in the same transaction as the
/// logout save. This is the cluster-wide lock behind "one writer per pilot": a server loads a pilot only once it
/// holds its row. A row older than <see cref="MapServer.LiveWindow"/> belongs to a server that is gone.
/// It also tells friends, clan and group members who is online and on which map.
/// </summary>
public sealed class OnlinePilot
{
    public long PilotId { get; set; }

    /// <summary>The zone server process (<see cref="MapServer.ServerId"/>).</summary>
    public required string ServerId { get; set; }
    public int MapId { get; set; }
    public DateTimeOffset HeartbeatAt { get; set; }
}
