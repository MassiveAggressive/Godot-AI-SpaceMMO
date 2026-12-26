using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: a ship in view gets ready to warp or to pass a portal (its glow shows), no longer does, or has just come out of
/// one. Where to or from is not told. A ship that sets off simply despawns.
/// </summary>
public readonly record struct WarpSignPacket(int EntityId, WarpSign Sign) : IPacket
{
    public PacketType Type => PacketType.WarpSign;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put((byte)Sign);
    }

    public static WarpSignPacket Read(NetDataReader reader) => new(reader.GetInt(), (WarpSign)reader.GetByte());
}
