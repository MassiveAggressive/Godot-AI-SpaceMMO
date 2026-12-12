using SpaceMMO.Shared.Social;

namespace SpaceMMO.Client.Social;

/// <summary>An invitation waiting for the player's answer, until <see cref="ExpiresAtLocalMs"/>.</summary>
public sealed record PendingInvite(InviteKind Kind, string From, string ClanName, double ExpiresAtLocalMs);
