using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// A packet: its <see cref="PacketType"/> byte is written by <see cref="PacketIO.Write{T}"/>,
/// the packet writes only its own fields. Reading is a static <c>Read</c> on each packet,
/// called after the type byte has been consumed.
/// </summary>
public interface IPacket
{
    PacketType Type { get; }
    void Serialize(NetDataWriter writer);
}
