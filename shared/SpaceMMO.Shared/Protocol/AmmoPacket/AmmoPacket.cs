using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the rounds left of <see cref="Type"/> after shots used some, with the selected
/// laser ammunition (another in stock when it ran out) and the selected rocket (another kind when it ran out).
/// </summary>
public readonly record struct AmmoPacket(AmmoType Selected, AmmoType Type, int Count, AmmoType SelectedRocket)
    : IPacket
{
    PacketType IPacket.Type => PacketType.Ammo;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Selected);
        writer.Put((byte)Type);
        writer.Put(Count);
        writer.Put((byte)SelectedRocket);
    }

    public static AmmoPacket Read(NetDataReader reader) =>
        new((AmmoType)reader.GetByte(), (AmmoType)reader.GetByte(), reader.GetInt(), (AmmoType)reader.GetByte());
}
