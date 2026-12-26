using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: a ship in view gets ready to warp or to pass a portal (its glow shows), or no longer does. Where to is not told. A ship
/// that sets off simply despawns.
/// </summary>
public readonly record struct WarpSignPacket(int EntityId, bool Preparing) : IPacket
{
    public PacketType Type => PacketType.WarpSign;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(EntityId);
        writer.Put(Preparing);
    }

    public static WarpSignPacket Read(NetDataReader reader) => new(reader.GetInt(), reader.GetBool());
}
