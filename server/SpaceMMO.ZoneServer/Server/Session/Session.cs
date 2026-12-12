using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// One connected client. A session starts unaccepted and is accepted by a valid Hello, which gives it a
/// <see cref="Observer.Ship"/>. As an <see cref="Observer"/> it sees the ships around that ship.
/// </summary>
public sealed class Session : Observer
{
    public Session(NetPeer peer)
    {
        Peer = peer;
        PacketBatch.Begin(Outbox);
    }

    public NetPeer Peer { get; }

    public string? PlayerName { get; set; }
    public bool IsAccepted => Ship is not null;

    /// <summary>Server time of the last accepted move command, for rate limiting.</summary>
    public long LastMoveCommandMs { get; set; } = long.MinValue / 2; // "long ago", without overflow in now - last

    /// <summary>Progress of this session only; saved to the database from Phase 4 on.</summary>
    public long Xp { get; set; }
    public long Credits { get; set; }

    /// <summary>Packets waiting to go out together as one <see cref="PacketBatch"/> (sent at the end of the tick).</summary>
    internal NetDataWriter Outbox { get; } = new();

    /// <summary>True if the outbox holds more than the batch header.</summary>
    internal bool HasPending => Outbox.Length > 1;
}
