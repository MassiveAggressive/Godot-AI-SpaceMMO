using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the player's target and whether it is firing at it, with lasers and with rockets the
/// pilot launched (<see cref="AttackPacket.Rockets"/>), or the ore its mining tools are on
/// (<see cref="MineOreId"/>, <see cref="CollectOrePacket"/>; then there is no target), as the server sees it. <see cref="Weapons"/> are the ones that work at it, by item id
/// (<see cref="WeaponsPacket"/>). Sent after each target or attack command, and when the server changes it (e.g. the target was destroyed).
/// </summary>
public readonly record struct CombatStatePacket(int TargetId, bool Attacking, bool RocketAttack = false, int MineOreId = 0,
    IReadOnlyList<int>? Weapons = null) : IPacket
{
    public PacketType Type => PacketType.CombatState;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(TargetId);
        writer.Put(Attacking);
        writer.Put(RocketAttack);
        writer.Put(MineOreId);
        WeaponsPacket.PutIds(writer, Weapons);
    }

    public static CombatStatePacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetBool(), reader.GetBool(), reader.GetInt(), WeaponsPacket.GetIds(reader));

    public bool Equals(CombatStatePacket other) =>
        TargetId == other.TargetId && Attacking == other.Attacking && RocketAttack == other.RocketAttack && MineOreId == other.MineOreId
        && (Weapons ?? []).SequenceEqual(other.Weapons ?? []);

    public override int GetHashCode() => HashCode.Combine(TargetId, Attacking, RocketAttack, MineOreId);
}
