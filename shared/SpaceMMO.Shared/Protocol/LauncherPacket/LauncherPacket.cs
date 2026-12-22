using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the ship's rocket launchers, for the quick bar's boxes: its <see cref="Count"/>
/// launchers (0 without any) load together and are all loaded at <see cref="ReadyMs"/> (server time; it takes
/// <see cref="ReloadMs"/>). Sent when any of it changes.
/// </summary>
public readonly record struct LauncherPacket(long ReadyMs, int ReloadMs, byte Count) : IPacket
{
    public PacketType Type => PacketType.Launcher;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ReadyMs);
        writer.Put(ReloadMs);
        writer.Put(Count);
    }

    public static LauncherPacket Read(NetDataReader reader) => new(reader.GetLong(), reader.GetInt(), reader.GetByte());
}
