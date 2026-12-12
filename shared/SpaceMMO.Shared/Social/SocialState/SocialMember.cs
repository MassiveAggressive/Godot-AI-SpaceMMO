namespace SpaceMMO.Shared.Social;

/// <summary>
/// A pilot in one of the player's lists (group, clan or friends): whether it is online and, if so, on which map.
/// <see cref="Role"/> matters only for clan members.
/// </summary>
public sealed record SocialMember(string Name, bool Online, int MapId, ClanRole Role = ClanRole.Member);
