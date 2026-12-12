using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

public static class PacketIO
{
    /// <summary>Clears <paramref name="writer"/> and writes the type byte and the packet.</summary>
    public static NetDataWriter Write<T>(NetDataWriter writer, in T packet) where T : IPacket
    {
        writer.Reset();
        writer.Put((byte)packet.Type);
        packet.Serialize(writer);
        return writer;
    }

    /// <summary>
    /// Reads the type byte. Returns false for an empty packet or an unknown type, which a server
    /// should treat as a misbehaving client.
    /// </summary>
    public static bool TryReadType(NetDataReader reader, out PacketType type)
    {
        type = default;
        if (!reader.TryGetByte(out var raw) || !Enum.IsDefined(typeof(PacketType), raw))
            return false;
        type = (PacketType)raw;
        return true;
    }
}
