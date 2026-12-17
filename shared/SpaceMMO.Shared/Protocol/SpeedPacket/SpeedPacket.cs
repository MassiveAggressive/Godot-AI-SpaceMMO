using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: the share of its speed the pilot's own ship has now (a slowing mine: 0.5 for a while, then 1).
/// The client predicts its own moves at that speed, so they match the server's.
/// </summary>
public readonly record struct SpeedPacket(float Factor) : IPacket
{
    public PacketType Type => PacketType.Speed;

    public void Serialize(NetDataWriter writer) => writer.Put(Factor);

    public static SpeedPacket Read(NetDataReader reader) => new(reader.GetFloat());
}
