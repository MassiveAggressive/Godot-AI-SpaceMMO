namespace SpaceMMO.Data;

/// <summary>
/// One row of the map directory: which zone server hosts a map right now. A zone server writes a row for each of
/// its maps when it starts, refreshes <see cref="HeartbeatAt"/> every few seconds and deletes its rows when it
/// shuts down cleanly. A row older than <see cref="LiveWindow"/> belongs to a server that is gone.
/// The account API reads it to send a pilot to its map's server; zone servers read it to hand players over.
/// </summary>
public sealed class MapServer
{
    /// <summary>A row whose heartbeat is older than this is ignored (its server stopped or hangs).</summary>
    public static readonly TimeSpan LiveWindow = TimeSpan.FromSeconds(15);

    /// <summary>How often a zone server refreshes its rows.</summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(5);

    public int MapId { get; set; }

    /// <summary>Address and UDP port clients connect to.</summary>
    public required string Host { get; set; }
    public int Port { get; set; }

    /// <summary>Unique per zone server process (a new one on every start).</summary>
    public required string ServerId { get; set; }

    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset HeartbeatAt { get; set; }

    public bool IsLive(DateTimeOffset now) => now - HeartbeatAt < LiveWindow;
}
