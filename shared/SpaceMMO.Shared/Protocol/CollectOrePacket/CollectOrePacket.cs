using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: the player turns the ship's mining tools on some ore (a small piece or an asteroid), or off (0). They
/// work while it is in their range, like lasers on a creature; the answer is a <see cref="CombatStatePacket"/>.
/// </summary>
public readonly record struct CollectOrePacket(int OreId) : IPacket
{
    public PacketType Type => PacketType.CollectOre;

    public void Serialize(NetDataWriter writer) => writer.Put(OreId);

    public static CollectOrePacket Read(NetDataReader reader) => new(reader.GetInt());
}
