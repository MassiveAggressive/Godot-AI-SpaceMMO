using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (everyone who sees the ship): ship <see cref="ShipId"/> starts a mining cycle of
/// <see cref="CycleMs"/> on asteroid <see cref="OreId"/> (sent for every cycle), or stopped (<see cref="OreId"/> 0).
/// Only for the picture: what was mined comes with the hold and the asteroid's new amount.
/// </summary>
public readonly record struct MiningPacket(int ShipId, int OreId, ushort CycleMs) : IPacket
{
    public PacketType Type => PacketType.Mining;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ShipId);
        writer.Put(OreId);
        writer.Put(CycleMs);
    }

    public static MiningPacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetInt(), reader.GetUShort());
}
