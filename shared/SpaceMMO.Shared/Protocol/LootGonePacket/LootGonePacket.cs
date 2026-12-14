using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: a loot box is gone, collected (<see cref="Collected"/>) or left too long.</summary>
public readonly record struct LootGonePacket(int LootId, bool Collected) : IPacket
{
    public PacketType Type => PacketType.LootGone;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(LootId);
        writer.Put(Collected);
    }

    public static LootGonePacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetBool());
}
