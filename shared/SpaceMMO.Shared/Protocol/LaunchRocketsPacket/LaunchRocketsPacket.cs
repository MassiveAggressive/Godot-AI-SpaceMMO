using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server: launch rockets at the locked target now. <see cref="Launcher"/> 1 (Space, or a rocket slot of
/// the quick bar): the rocket launcher fires if it has reloaded. 2 (a salvo rocket slot): the multi rocket launcher
/// fires as many rockets as it has loaded.
/// </summary>
public readonly record struct LaunchRocketsPacket(byte Launcher = LaunchRocketsPacket.RocketLauncher) : IPacket
{
    public const byte RocketLauncher = 1;
    public const byte MultiLauncher = 2;

    public PacketType Type => PacketType.LaunchRockets;

    public void Serialize(NetDataWriter writer) => writer.Put(Launcher);

    public static LaunchRocketsPacket Read(NetDataReader reader) => new(reader.GetByte());
}
