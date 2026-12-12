using LiteNetLib.Utils;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: <see cref="From"/> invites the player to its group or clan (<see cref="ClanName"/> then names
/// the clan). Answered with <see cref="SocialActionType.GroupAccept"/>/<c>Decline</c> or the clan ones, naming
/// <see cref="From"/>; valid for <see cref="SocialRules.InviteLifetimeMs"/>.
/// </summary>
public readonly record struct InvitePacket(InviteKind Kind, string From, string ClanName) : IPacket
{
    public PacketType Type => PacketType.Invite;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Kind);
        writer.Put(From);
        writer.Put(ClanName);
    }

    public static InvitePacket Read(NetDataReader reader) =>
        new((InviteKind)reader.GetByte(), reader.GetString(64), reader.GetString(64));
}
