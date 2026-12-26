using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server: call off the warp or passage through a portal the ship is getting ready for.</summary>
public readonly record struct WarpCancelPacket : IPacket
{
    public PacketType Type => PacketType.WarpCancel;

    public void Serialize(NetDataWriter writer) { }

    public static WarpCancelPacket Read(NetDataReader reader) => new();
}
