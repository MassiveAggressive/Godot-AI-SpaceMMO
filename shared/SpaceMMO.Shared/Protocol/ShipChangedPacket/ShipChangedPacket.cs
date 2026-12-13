using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: a player switched ships, changed equipment or bought a drone, so its hull type, maximums or
/// drones (<see cref="Economy.DroneLook"/>) changed.
/// </summary>
public readonly record struct ShipChangedPacket(
    int EntityId, ShipType ShipType, int MaxHull, int MaxShield, int Hull, int Shield, int Drones = 0) : IPacket
{
    public PacketType Type => PacketType.ShipChanged;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put((byte)ShipType);
        writer.Put(MaxHull);
        writer.Put(MaxShield);
        writer.Put(Hull);
        writer.Put(Shield);
        writer.Put(Drones);
    }

    public static ShipChangedPacket Read(NetDataReader reader) => new(
        reader.GetInt(), (ShipType)reader.GetByte(), reader.GetInt(), reader.GetInt(), reader.GetInt(), reader.GetInt(),
        reader.GetInt());
}
