using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: a rocket reached its target and did <see cref="Damage"/>, for the damage number. Hull and
/// shield values arrive separately in <see cref="HealthPacket"/>. Sent unreliably.
/// </summary>
public readonly record struct RocketHitPacket(int AttackerId, int TargetId, int Damage) : IPacket
{
    public PacketType Type => PacketType.RocketHit;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(AttackerId);
        writer.Put(TargetId);
        writer.Put(Damage);
    }

    public static RocketHitPacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetInt(), reader.GetInt());
}
