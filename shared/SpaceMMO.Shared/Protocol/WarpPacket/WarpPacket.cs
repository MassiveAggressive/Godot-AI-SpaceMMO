using LiteNetLib.Utils;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: get ready to warp to a tower of a planet or moon of this star system (<see cref="WarpRules"/>). The
/// ship stops firing and mining; doing either again, or damage out in the open, calls the warp off.
/// Sent again for another tower, the wait starts anew. The server answers with
/// <see cref="WarpStatePacket"/> or a notice.
/// </summary>
public readonly record struct WarpPacket(int MapId, TowerSide Tower) : IPacket
{
    public PacketType Type => PacketType.Warp;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(MapId);
        writer.Put((byte)Tower);
    }

    public static WarpPacket Read(NetDataReader reader) => new(reader.GetInt(), (TowerSide)reader.GetByte());
}
