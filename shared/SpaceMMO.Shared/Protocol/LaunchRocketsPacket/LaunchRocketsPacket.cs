using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: launch rockets at the locked target now (Space, or the rocket slot of the quick bar). The rocket
/// launcher fires if it has reloaded; the multi rocket launcher fires whatever it has loaded.
/// </summary>
public readonly record struct LaunchRocketsPacket : IPacket
{
    public PacketType Type => PacketType.LaunchRockets;

    public void Serialize(NetDataWriter writer) { }

    public static LaunchRocketsPacket Read(NetDataReader reader) => new();
}
