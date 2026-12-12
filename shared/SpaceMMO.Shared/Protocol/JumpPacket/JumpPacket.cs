using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server: jump through the gate <see cref="GateId"/> (the ship must be next to it).</summary>
public readonly record struct JumpPacket(int GateId) : IPacket
{
    public PacketType Type => PacketType.Jump;

    public void Serialize(NetDataWriter writer) => writer.Put(GateId);

    public static JumpPacket Read(NetDataReader reader) => new(reader.GetInt());
}
