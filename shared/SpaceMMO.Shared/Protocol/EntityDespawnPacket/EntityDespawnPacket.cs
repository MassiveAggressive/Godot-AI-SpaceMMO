using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: an entity left view (or the game).</summary>
public readonly record struct EntityDespawnPacket(int EntityId) : IPacket
{
    public PacketType Type => PacketType.EntityDespawn;

    public void Serialize(NetDataWriter writer) => writer.Put(EntityId);

    public static EntityDespawnPacket Read(NetDataReader reader) => new(reader.GetInt());
}
