using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client (owner only): a short message to show the player, e.g. why a jump was refused.</summary>
public readonly record struct NoticePacket(string Message) : IPacket
{
    public PacketType Type => PacketType.Notice;

    public void Serialize(NetDataWriter writer) => writer.Put(Message);

    public static NoticePacket Read(NetDataReader reader) => new(reader.GetString(512));
}
