using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): where the ship's launchers are, for the quick bar's boxes: the rocket launcher is
/// loaded at <see cref="RocketReadyMs"/> (server time; it takes <see cref="RocketReloadMs"/>, 0 without one), the
/// multi rocket launcher holds <see cref="SalvoLoaded"/> of <see cref="SalvoSize"/> rockets (0 without one) and loads
/// the next at <see cref="SalvoNextMs"/> (every <see cref="SalvoReloadMs"/>), and the mine layer may lay again at
/// <see cref="MineReadyMs"/> (every <see cref="MineReloadMs"/>, 0 without one). Sent when any of it changes.
/// </summary>
public readonly record struct LauncherPacket(
    long RocketReadyMs,
    int RocketReloadMs,
    byte SalvoLoaded,
    byte SalvoSize,
    long SalvoNextMs,
    int SalvoReloadMs,
    long MineReadyMs,
    int MineReloadMs) : IPacket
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
    }

    public static LauncherPacket Read(NetDataReader reader) =>
        new(reader.GetLong(), reader.GetInt(), reader.GetByte(), reader.GetByte(), reader.GetLong(), reader.GetInt(),
            reader.GetLong(), reader.GetInt());
}
