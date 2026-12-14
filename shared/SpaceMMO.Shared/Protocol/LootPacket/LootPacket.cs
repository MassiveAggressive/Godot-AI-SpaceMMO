using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (the killer only): an NPC left materials behind at (<see cref="X"/>, <see cref="Y"/>). Flying
/// over the box collects it; it goes away after a while (<see cref="LootGonePacket"/>).
/// </summary>
public readonly record struct LootPacket(int LootId, float X, float Y) : IPacket
{
    public PacketType Type => PacketType.Loot;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(LootId);
        writer.Put(X);
        writer.Put(Y);
    }

    public static LootPacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetFloat(), reader.GetFloat());
}
