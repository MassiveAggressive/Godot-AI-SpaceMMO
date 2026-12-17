using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server: lay a mine of <see cref="Mine"/> where the ship is (the mine layer must be ready).</summary>
public readonly record struct LayMinePacket(AmmoType Mine) : IPacket
{
    public PacketType Type => PacketType.LayMine;

    public void Serialize(NetDataWriter writer) => writer.Put((byte)Mine);

    public static LayMinePacket Read(NetDataReader reader) => new((AmmoType)reader.GetByte());
}
