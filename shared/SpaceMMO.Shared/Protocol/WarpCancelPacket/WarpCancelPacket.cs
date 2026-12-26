using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Client -> server: call off the warp the ship is getting ready for (once under way it cannot be stopped).</summary>
public readonly record struct WarpCancelPacket : IPacket
{
    public PacketType Type => PacketType.WarpCancel;

    public void Serialize(NetDataWriter writer) { }

    public static WarpCancelPacket Read(NetDataReader reader) => new();
}
