using LiteNetLib.Utils;
using SpaceMMO.Shared.Movement;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: an entity changed course. Sent only on change, never per tick.</summary>
public readonly record struct EntityMovePacket(int EntityId, MoveState Move) : IPacket
{
    public PacketType Type => PacketType.EntityMove;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        Move.Serialize(writer);
    }

    public static EntityMovePacket Read(NetDataReader reader) => new(reader.GetInt(), MoveState.Read(reader));
}
