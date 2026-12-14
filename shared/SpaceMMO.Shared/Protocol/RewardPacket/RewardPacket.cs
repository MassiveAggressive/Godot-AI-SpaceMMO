using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client (owner only): XP, credits and Eter gained, with the new totals.</summary>
public readonly record struct RewardPacket(int Xp, int Credits, long TotalXp, long TotalCredits, int Eter = 0,
    long TotalEter = 0) : IPacket
{
    public PacketType Type => PacketType.Reward;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Xp);
        writer.Put(Credits);
        writer.Put(TotalXp);
        writer.Put(TotalCredits);
        writer.Put(Eter);
        writer.Put(TotalEter);
    }

    public static RewardPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetLong(), reader.GetLong(), reader.GetInt(), reader.GetLong());
}
