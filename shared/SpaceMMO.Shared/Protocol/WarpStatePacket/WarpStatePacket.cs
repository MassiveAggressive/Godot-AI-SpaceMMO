using LiteNetLib.Utils;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: the pilot's own warp or passage through a portal began, changed (another target, into or out of a
/// safe zone) or was called off. Once ready a Welcome on the new map follows. Times are server milliseconds.
/// </summary>
public readonly record struct WarpStatePacket(WarpPhase Phase, WarpTarget Target, long StartMs, long EndMs) : IPacket
{
    /// <summary>In place of a tower: through the portal.</summary>
    private const byte Portal = 255;

    public PacketType Type => PacketType.WarpState;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put((byte)Phase);
        writer.Put(Target.MapId);
        writer.Put(Target.Tower is { } side ? (byte)side : Portal);
        writer.Put(StartMs);
        writer.Put(EndMs);
    }

    public static WarpStatePacket Read(NetDataReader reader)
    {
        var phase = (WarpPhase)reader.GetByte();
        var mapId = reader.GetInt();
        var tower = reader.GetByte();
        return new(phase, new WarpTarget(mapId, tower == Portal ? null : (TowerSide)tower), reader.GetLong(), reader.GetLong());
    }
}
