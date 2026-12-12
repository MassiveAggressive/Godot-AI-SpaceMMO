using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server: "fly my ship to this point". The server clamps it to the map and decides the course.</summary>
public readonly record struct MoveToPacket(float X, float Y) : IPacket
{
    public PacketType Type => PacketType.MoveTo;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(X);
        writer.Put(Y);
    }

    public static MoveToPacket Read(NetDataReader reader) => new(reader.GetFloat(), reader.GetFloat());
}
