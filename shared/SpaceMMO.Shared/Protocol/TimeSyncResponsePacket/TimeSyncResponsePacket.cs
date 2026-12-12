using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client, answer to <see cref="TimeSyncRequestPacket"/> with the server clock at reply time.</summary>
public readonly record struct TimeSyncResponsePacket(double ClientTimeMs, long ServerTimeMs) : IPacket
{
    public PacketType Type => PacketType.TimeSyncResponse;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ClientTimeMs);
        writer.Put(ServerTimeMs);
    }

    public static TimeSyncResponsePacket Read(NetDataReader reader) => new(reader.GetDouble(), reader.GetLong());
}
