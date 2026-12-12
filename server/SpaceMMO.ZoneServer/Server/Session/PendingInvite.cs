using SpaceMMO.Shared.Social;

namespace SpaceMMO.ZoneServer;

/// <summary>An invitation a player got and has not answered yet; kept in memory by the player's zone server.</summary>
internal sealed record PendingInvite(InviteKind Kind, string FromName, long FromPilot, long ClanId, long ExpiresMs);
