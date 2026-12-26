using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: get ready to pass through the portal the ship is at, to the neighbouring star system whose portal is
/// on map <see cref="MapId"/> (one of <see cref="World.PortalDefinition.Exits"/>). Like a <see cref="WarpPacket"/> otherwise.
/// </summary>
public readonly record struct JumpPacket(int MapId) : IPacket
{
    public PacketType Type => PacketType.Jump;

    public void Serialize(NetDataWriter writer) => writer.Put(MapId);

    public static JumpPacket Read(NetDataReader reader) => new(reader.GetInt());
}
