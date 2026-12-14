using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: the player clicked a loot box of theirs. The ship flies right onto it and collects it there; any
/// other move command gives up on it.
/// </summary>
public readonly record struct CollectLootPacket(int LootId) : IPacket
{
    public PacketType Type => PacketType.CollectLoot;

    public void Serialize(NetDataWriter writer) => writer.Put(LootId);

    public static CollectLootPacket Read(NetDataReader reader) => new(reader.GetInt());
}
