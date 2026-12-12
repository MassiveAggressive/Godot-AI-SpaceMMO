using LiteNetLib.Utils;
using SpaceMMO.Shared.Net;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server, first packet after connecting.</summary>
public readonly record struct HelloPacket(int ProtocolVersion, string PlayerName) : IPacket
{
    public PacketType Type => PacketType.Hello;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ProtocolVersion);
        writer.Put(PlayerName);
    }

    public static HelloPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetString(NetConfig.MaxPlayerNameLength));
}
