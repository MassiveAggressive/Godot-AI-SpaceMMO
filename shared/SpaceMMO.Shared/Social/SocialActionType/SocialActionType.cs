namespace SpaceMMO.Shared.Social;

/// <summary>
/// Social commands (<c>SocialActionPacket</c>). <c>Name</c> is a pilot's name unless noted. Values are part of the
/// protocol.
/// </summary>
public enum SocialActionType : byte
{
    GroupInvite = 1,
    /// <summary>Name: the inviter.</summary>
    GroupAccept = 2,
    /// <summary>Name: the inviter.</summary>
    GroupDecline = 3,
    GroupLeave = 4,
    GroupKick = 5,
    /// <summary>Name: the clan's name; Extra: its tag.</summary>
    ClanCreate = 6,
    ClanInvite = 7,
    /// <summary>Name: the inviter.</summary>
    ClanAccept = 8,
    /// <summary>Name: the inviter.</summary>
    ClanDecline = 9,
    ClanLeave = 10,
    ClanKick = 11,
    ClanDisband = 12,
    FriendAdd = 13,
    FriendRemove = 14,
}
