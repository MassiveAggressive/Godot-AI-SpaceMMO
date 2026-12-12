using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the selected ammunition and the rounds left of it, after shots used some or
/// it ran out (then <see cref="Selected"/> is standard again).
/// </summary>
public readonly record struct AmmoPacket(AmmoType Selected, AmmoType Type, int Count) : IPacket
{
    PacketType IPacket.Type => PacketType.Ammo;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Selected);
        writer.Put((byte)Type);
        writer.Put(Count);
    }

    public static AmmoPacket Read(NetDataReader reader) =>
        new((AmmoType)reader.GetByte(), (AmmoType)reader.GetByte(), reader.GetInt());
}
