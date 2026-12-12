using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server: lock onto an entity (0 = clear). Selecting another target stops attacking.</summary>
public readonly record struct SelectTargetPacket(int TargetId) : IPacket
{
    public PacketType Type => PacketType.SelectTarget;

    public void Serialize(NetDataWriter writer) => writer.Put(TargetId);

    public static SelectTargetPacket Read(NetDataReader reader) => new(reader.GetInt());
}
