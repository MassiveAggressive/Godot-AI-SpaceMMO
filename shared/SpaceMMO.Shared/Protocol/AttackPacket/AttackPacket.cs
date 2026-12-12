using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server: start or stop firing at the selected target.</summary>
public readonly record struct AttackPacket(bool Enabled) : IPacket
{
    public PacketType Type => PacketType.Attack;

    public void Serialize(NetDataWriter writer) => writer.Put(Enabled);

    public static AttackPacket Read(NetDataReader reader) => new(reader.GetBool());
}
