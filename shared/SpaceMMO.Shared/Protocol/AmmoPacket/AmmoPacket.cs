using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the rounds left of <see cref="Type"/> after shots (or mines) used some, with the
/// selected laser ammunition (another in stock when it ran out) and the selected rockets of the rocket launcher and of
/// the multi rocket launcher (another kind when they ran out).
/// </summary>
public readonly record struct AmmoPacket(AmmoType Selected, AmmoType Type, int Count, AmmoType SelectedRocket,
    AmmoType SelectedSalvo) : IPacket
{
    PacketType IPacket.Type => PacketType.Ammo;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Selected);
        writer.Put((byte)Type);
        writer.Put(Count);
        writer.Put((byte)SelectedRocket);
        writer.Put((byte)SelectedSalvo);
    }

    public static AmmoPacket Read(NetDataReader reader) =>
        new((AmmoType)reader.GetByte(), (AmmoType)reader.GetByte(), reader.GetInt(), (AmmoType)reader.GetByte(),
            (AmmoType)reader.GetByte());
}
