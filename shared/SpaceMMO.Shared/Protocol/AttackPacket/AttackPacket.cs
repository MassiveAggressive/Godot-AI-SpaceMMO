using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: start or stop attacking the selected target. Starting is with the lasers (the launchers join in
/// unless the pilot turned that off) or, with <paramref name="Rockets"/>, with the rockets alone; stopping stops
/// everything or, with <paramref name="Rockets"/>, only the rockets.
/// </summary>
public readonly record struct AttackPacket(bool Enabled, bool Rockets = false) : IPacket
{
    public PacketType Type => PacketType.Attack;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Enabled);
        writer.Put(Rockets);
    }

    public static AttackPacket Read(NetDataReader reader) => new(reader.GetBool(), reader.GetBool());
}
