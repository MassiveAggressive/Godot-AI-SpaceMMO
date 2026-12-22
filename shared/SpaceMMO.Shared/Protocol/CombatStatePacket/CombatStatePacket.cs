using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the player's target and whether it is firing at it, with lasers and with rockets the
/// pilot launched (<see cref="AttackPacket.Rockets"/>), as the server sees it. Sent after each target or attack command, and when the server changes it (e.g. the target was destroyed).
/// </summary>
public readonly record struct CombatStatePacket(int TargetId, bool Attacking, bool RocketAttack = false) : IPacket
{
    public PacketType Type => PacketType.CombatState;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(TargetId);
        writer.Put(Attacking);
        writer.Put(RocketAttack);
    }

    public static CombatStatePacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetBool(), reader.GetBool());
}
