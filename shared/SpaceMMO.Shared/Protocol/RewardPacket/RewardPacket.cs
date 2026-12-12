using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client (owner only): XP and credits gained, with the new totals.</summary>
public readonly record struct RewardPacket(int Xp, int Credits, long TotalXp, long TotalCredits) : IPacket
{
    public PacketType Type => PacketType.Reward;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Xp);
        writer.Put(Credits);
        writer.Put(TotalXp);
        writer.Put(TotalCredits);
    }

    public static RewardPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetLong(), reader.GetLong());
}
