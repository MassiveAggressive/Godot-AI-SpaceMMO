using LiteNetLib.Utils;
using SpaceMMO.Shared.Social;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: a group, clan or friends command (<see cref="SocialActionType"/> says what
/// <see cref="Name"/> and <see cref="Extra"/> mean). The answer is a new <see cref="SocialStatePacket"/> or a
/// <see cref="NoticePacket"/> saying why not.
/// </summary>
public readonly record struct SocialActionPacket(SocialActionType Action, string Name, string Extra) : IPacket
{
    public PacketType Type => PacketType.SocialAction;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Action);
        writer.Put(Name);
        writer.Put(Extra);
    }

    public static SocialActionPacket Read(NetDataReader reader) =>
        new((SocialActionType)reader.GetByte(), reader.GetString(64), reader.GetString(64));
}
