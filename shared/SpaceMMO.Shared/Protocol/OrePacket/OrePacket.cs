using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (everyone on the map; on arrival, every ore lying there): an ore crystal lies at
/// (<see cref="X"/>, <see cref="Y"/>) for anyone to pick up (<see cref="CollectOrePacket"/>). It stays until someone
/// does (<see cref="OreGonePacket"/>).
/// </summary>
public readonly record struct OrePacket(int OreId, MaterialType Ore, float X, float Y) : IPacket
{
    public PacketType Type => PacketType.Ore;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(OreId);
        writer.Put((byte)Ore);
        writer.Put(X);
        writer.Put(Y);
    }

    public static OrePacket Read(NetDataReader reader) =>
        new(reader.GetInt(), (MaterialType)reader.GetByte(), reader.GetFloat(), reader.GetFloat());
}
