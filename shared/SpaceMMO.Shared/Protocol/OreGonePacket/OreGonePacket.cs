using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client (everyone on the map): an ore crystal was picked up, by <see cref="CollectorId"/> (a ship id).</summary>
public readonly record struct OreGonePacket(int OreId, int CollectorId) : IPacket
{
    public PacketType Type => PacketType.OreGone;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(OreId);
        writer.Put(CollectorId);
    }

    public static OreGonePacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetInt());
}
