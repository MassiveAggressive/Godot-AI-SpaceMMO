using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A message between zone servers (<see cref="ClusterBus"/>), as JSON. One flat shape for every
/// <see cref="BusKind"/>; each uses only the fields it needs. Every server, the sender included, receives every
/// message and acts on the pilots it hosts.
/// </summary>
public sealed record BusMessage
{
    public BusKind Kind { get; init; }

    /// <summary>The pilots it is for; null means everyone (global chat).</summary>
    public long[]? Pilots { get; init; }

    public ChatChannel Channel { get; init; }
    public string From { get; init; } = "";
    public Faction FromFaction { get; init; }
    public string To { get; init; } = "";
    public string Text { get; init; } = "";

    public InviteKind InviteKind { get; init; }
    public long FromPilot { get; init; }
    public long ClanId { get; init; }
    public string ClanName { get; init; } = "";

    /// <summary>For <see cref="BusKind.Kick"/>: the server that must let the pilot go.</summary>
    public string ServerId { get; init; } = "";
}
