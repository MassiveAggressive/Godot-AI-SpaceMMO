using LiteNetLib.Utils;
using SpaceMMO.Shared.Movement;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: an entity came into view (or the client just arrived and sees it for the first time).</summary>
public readonly record struct EntitySpawnPacket(int EntityId, EntityKind Kind, string Name, MoveState Move) : IPacket
{
    public PacketType Type => PacketType.EntitySpawn;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put((byte)Kind);
        writer.Put(Name);
        Move.Serialize(writer);
    }

    public static EntitySpawnPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), (EntityKind)reader.GetByte(), reader.GetString(), MoveState.Read(reader));
}
