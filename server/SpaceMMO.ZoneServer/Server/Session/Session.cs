using LiteNetLib;

namespace SpaceMMO.ZoneServer;

/// <summary>One connected client. A session starts unauthenticated and is accepted by a valid Hello.</summary>
public sealed class Session(NetPeer peer)
{
    public NetPeer Peer { get; } = peer;

    /// <summary>The player id the client sees; for now the LiteNetLib peer id.</summary>
    public int PlayerId => Peer.Id;

    public string? PlayerName { get; set; }
    public bool IsAccepted => PlayerName is not null;
}
