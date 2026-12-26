using LiteNetLib.Utils;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: the pilot's own warp began, changed (hit by an enemy player, went into or out of a safe zone), set
/// off or was called off. Times are server milliseconds: when the phase began and when it ends.
/// </summary>
public readonly record struct WarpStatePacket(WarpPhase Phase, int MapId, TowerSide Tower, long StartMs, long EndMs) : IPacket
{
    public PacketType Type => PacketType.WarpState;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Phase);
        writer.Put(MapId);
        writer.Put((byte)Tower);
        writer.Put(StartMs);
        writer.Put(EndMs);
    }

    public static WarpStatePacket Read(NetDataReader reader) =>
        new((WarpPhase)reader.GetByte(), reader.GetInt(), (TowerSide)reader.GetByte(), reader.GetLong(), reader.GetLong());
}
