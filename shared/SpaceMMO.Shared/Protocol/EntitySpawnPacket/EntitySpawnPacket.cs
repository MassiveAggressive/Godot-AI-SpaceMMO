using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: an entity came into view (or the client just arrived and sees it for the first time).
/// Maximum hull and shield follow from <see cref="ShipType"/> via <see cref="ShipCatalog"/>.
/// </summary>
public readonly record struct EntitySpawnPacket(
    int EntityId, EntityKind Kind, ShipType ShipType, string Name, MoveState Move, int Hull, int Shield) : IPacket
{
    public PacketType Type => PacketType.EntitySpawn;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put((byte)Kind);
        writer.Put((byte)ShipType);
        writer.Put(Name);
        Move.Serialize(writer);
        writer.Put(Hull);
        writer.Put(Shield);
    }

    public static EntitySpawnPacket Read(NetDataReader reader) => new(
        reader.GetInt(), (EntityKind)reader.GetByte(), (ShipType)reader.GetByte(), reader.GetString(),
        MoveState.Read(reader), reader.GetInt(), reader.GetInt());
}
