using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: the player clicked some ore (a small piece or an asteroid). The ship flies into the range of its
/// mining tools and mines it.
/// </summary>
public readonly record struct CollectOrePacket(int OreId) : IPacket
{
    public PacketType Type => PacketType.CollectOre;

    public void Serialize(NetDataWriter writer) => writer.Put(OreId);

    public static CollectOrePacket Read(NetDataReader reader) => new(reader.GetInt());
}
