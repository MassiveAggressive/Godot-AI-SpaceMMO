using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: a shop, hangar or ammunition command. The server answers with a <see cref="HangarPacket"/>.
/// The meaning of <see cref="Arg"/>, <see cref="Count"/> and <see cref="Target"/> depends on <see cref="Action"/>.
/// </summary>
public readonly record struct HangarActionPacket(HangarActionType Action, int Arg, int Count = 0, int Target = 0) : IPacket
{
    public PacketType Type => PacketType.HangarAction;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Action);
        writer.Put(Arg);
        writer.Put(Count);
        writer.Put(Target);
    }

    public static HangarActionPacket Read(NetDataReader reader) =>
        new((HangarActionType)reader.GetByte(), reader.GetInt(), reader.GetInt(), reader.GetInt());
}
