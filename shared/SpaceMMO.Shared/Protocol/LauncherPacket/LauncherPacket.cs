using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): where the ship's launchers are, for the quick bar's boxes: the rocket launcher is
/// loaded at <see cref="RocketReadyMs"/> (server time; it takes <see cref="RocketReloadMs"/>, 0 without one), the
/// multi rocket launcher holds <see cref="SalvoLoaded"/> of <see cref="SalvoSize"/> rockets (0 without one) and loads
/// the next at <see cref="SalvoNextMs"/> (every <see cref="SalvoReloadMs"/>), and the mine layer may lay again at
/// <see cref="MineReadyMs"/> (every <see cref="MineReloadMs"/>, 0 without one). The teleporter may be used again at
/// <see cref="TeleportReadyMs"/> (every <see cref="TeleportReloadMs"/>, 0 without one); while a teleport is on its
/// way, <see cref="TeleportAtMs"/> says when the ship goes (0 otherwise). Sent when any of it changes.
/// </summary>
public readonly record struct LauncherPacket(
    long RocketReadyMs,
    int RocketReloadMs,
    byte SalvoLoaded,
    byte SalvoSize,
    long SalvoNextMs,
    int SalvoReloadMs,
    long MineReadyMs,
    int MineReloadMs,
    long TeleportReadyMs = 0,
    int TeleportReloadMs = 0,
    long TeleportAtMs = 0) : IPacket
{
    public PacketType Type => PacketType.Launcher;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(RocketReadyMs);
        writer.Put(RocketReloadMs);
        writer.Put(SalvoLoaded);
        writer.Put(SalvoSize);
        writer.Put(SalvoNextMs);
        writer.Put(SalvoReloadMs);
        writer.Put(MineReadyMs);
        writer.Put(MineReloadMs);
        writer.Put(TeleportReadyMs);
        writer.Put(TeleportReloadMs);
        writer.Put(TeleportAtMs);
    }

    public static LauncherPacket Read(NetDataReader reader) =>
        new(reader.GetLong(), reader.GetInt(), reader.GetByte(), reader.GetByte(), reader.GetLong(), reader.GetInt(),
            reader.GetLong(), reader.GetInt(), reader.GetLong(), reader.GetInt(), reader.GetLong());
}
