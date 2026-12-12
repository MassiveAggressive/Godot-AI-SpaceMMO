using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: an entity was destroyed (0 = no killer). The client removes it; a player ship comes back
/// later with a new <see cref="EntitySpawnPacket"/> under the same id.
/// </summary>
public readonly record struct DeathPacket(int EntityId, int KillerId) : IPacket
{
    public PacketType Type => PacketType.Death;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put(KillerId);
    }

    public static DeathPacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetInt());
}
