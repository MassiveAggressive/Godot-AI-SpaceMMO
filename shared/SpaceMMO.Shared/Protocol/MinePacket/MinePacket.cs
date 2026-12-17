using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: a mine of <see cref="Mine"/> lies at (<see cref="X"/>, <see cref="Y"/>), laid by
/// <see cref="OwnerId"/>; it is armed from <see cref="ArmedAtMs"/> (server time). It goes off or away later
/// (<see cref="MineGonePacket"/>).
/// </summary>
public readonly record struct MinePacket(int MineId, AmmoType Mine, float X, float Y, long ArmedAtMs, int OwnerId) : IPacket
{
    public PacketType Type => PacketType.Mine;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(MineId);
        writer.Put((byte)Mine);
        writer.Put(X);
        writer.Put(Y);
        writer.Put(ArmedAtMs);
        writer.Put(OwnerId);
    }

    public static MinePacket Read(NetDataReader reader) =>
        new(reader.GetInt(), (AmmoType)reader.GetByte(), reader.GetFloat(), reader.GetFloat(), reader.GetLong(), reader.GetInt());
}
