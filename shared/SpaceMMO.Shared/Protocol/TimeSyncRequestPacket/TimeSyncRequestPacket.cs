using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server. <see cref="ClientTimeMs"/> is echoed back so the client can measure the round trip.</summary>
public readonly record struct TimeSyncRequestPacket(double ClientTimeMs) : IPacket
{
    public PacketType Type => PacketType.TimeSyncRequest;

    public void Serialize(NetDataWriter writer) => writer.Put(ClientTimeMs);

    public static TimeSyncRequestPacket Read(NetDataReader reader) => new(reader.GetDouble());
}
