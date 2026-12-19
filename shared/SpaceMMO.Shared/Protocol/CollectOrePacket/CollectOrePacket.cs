using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: the player clicked an ore crystal. The ship flies right onto it and picks it up there, if nobody
/// got there first; any other move command gives up on it.
/// </summary>
public readonly record struct CollectOrePacket(int OreId) : IPacket
{
    public PacketType Type => PacketType.CollectOre;

    public void Serialize(NetDataWriter writer) => writer.Put(OreId);

    public static CollectOrePacket Read(NetDataReader reader) => new(reader.GetInt());
}
