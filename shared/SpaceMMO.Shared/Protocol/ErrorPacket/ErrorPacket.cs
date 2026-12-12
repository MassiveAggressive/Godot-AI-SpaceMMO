using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client, why the server is disconnecting the client. It is sent inside the disconnect packet
/// (the client reads it from <c>DisconnectInfo.AdditionalData</c>).
/// </summary>
public readonly record struct ErrorPacket(ErrorCode Code, string Message) : IPacket
{
    public PacketType Type => PacketType.Error;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Code);
        writer.Put(Message);
    }

    public static ErrorPacket Read(NetDataReader reader) =>
        new((ErrorCode)reader.GetByte(), reader.GetString());
}
