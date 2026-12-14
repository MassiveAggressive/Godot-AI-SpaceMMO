using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client: whether selling is unlocked for this session (answer to <see cref="UnlockSellingPacket"/>).</summary>
public readonly record struct SellLockPacket(bool Unlocked) : IPacket
{
    public PacketType Type => PacketType.SellLock;

    public void Serialize(NetDataWriter writer) => writer.Put(Unlocked);

    public static SellLockPacket Read(NetDataReader reader) => new(reader.GetBool());
}
