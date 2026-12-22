using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: <see cref="Count"/> guided rockets left the attacker for the target (one from a rocket
/// launcher, leaving <c>RocketFlight.SalvoGapMs</c> one after another). <see cref="Seed"/> gives each rocket's launch angle
/// (<c>RocketFlight.LaunchAngle</c>), so the client draws the path the server flies. Only for the effect: the hit
/// comes as a <see cref="RocketHitPacket"/> when they arrive. Sent unreliably.
/// </summary>
public readonly record struct RocketPacket(int AttackerId, int TargetId, int Count, ushort Seed) : IPacket
{
    public PacketType Type => PacketType.Rocket;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(AttackerId);
        writer.Put(TargetId);
        writer.Put((byte)Count);
        writer.Put(Seed);
    }

    public static RocketPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetByte(), reader.GetUShort());
}
