using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: a mine is gone: it went off (<see cref="Exploded"/>, with its effect) or lay too long.</summary>
public readonly record struct MineGonePacket(int MineId, bool Exploded) : IPacket
{
    public PacketType Type => PacketType.MineGone;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(MineId);
        writer.Put(Exploded);
    }

    public static MineGonePacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetBool());
}
