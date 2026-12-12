using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: current hull and shield of an entity (at most once per tick per entity).</summary>
public readonly record struct HealthPacket(int EntityId, int Hull, int Shield) : IPacket
{
    public PacketType Type => PacketType.Health;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put(Hull);
        writer.Put(Shield);
    }

    public static HealthPacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetInt(), reader.GetInt());
}
