using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: a laser shot, for the beam and the damage number. Sent unreliably: a lost shot only loses an
/// effect, since hull and shield values arrive separately in <see cref="HealthPacket"/>.
/// </summary>
public readonly record struct ShotPacket(int AttackerId, int TargetId, int Damage, bool Hit) : IPacket
{
    public PacketType Type => PacketType.Shot;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(AttackerId);
        writer.Put(TargetId);
        writer.Put(Damage);
        writer.Put(Hit);
    }

    public static ShotPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetInt(), reader.GetBool());
}
