using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: a player switched ships or changed equipment, so its hull type or maximums changed.</summary>
public readonly record struct ShipChangedPacket(
    int EntityId, ShipType ShipType, int MaxHull, int MaxShield, int Hull, int Shield) : IPacket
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
    }

    public static ShipChangedPacket Read(NetDataReader reader) => new(
        reader.GetInt(), (ShipType)reader.GetByte(), reader.GetInt(), reader.GetInt(), reader.GetInt(), reader.GetInt());
}
