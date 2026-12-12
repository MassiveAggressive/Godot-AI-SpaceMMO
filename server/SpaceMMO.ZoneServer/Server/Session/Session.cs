using LiteNetLib;

namespace SpaceMMO.ZoneServer;

/// <summary>One connected client. A session starts unaccepted and is accepted by a valid Hello.</summary>
public sealed class Session(NetPeer peer)
{
    public NetPeer Peer { get; } = peer;

    public string? PlayerName { get; set; }
    public bool IsAccepted => Ship is not null;

    /// <summary>The ship this client controls, set when Hello is accepted.</summary>
    public ShipEntity? Ship { get; set; }

    /// <summary>Server time of the last accepted move command, for rate limiting.</summary>
    public long LastMoveCommandMs { get; set; } = long.MinValue / 2; // "long ago", without overflow in now - last

    /// <summary>Progress of this session only; saved to the database from Phase 4 on.</summary>
    public long Xp { get; set; }
    public long Credits { get; set; }
}
