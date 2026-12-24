using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client (owner only): the ship's rocket launchers, for the quick bar's boxes, and when each is loaded
/// (server time; it takes <see cref="ReloadMs"/>). Those that fired together load together. Sent when any of it changes.
/// </summary>
public readonly record struct LauncherPacket(int ReloadMs, IReadOnlyList<LauncherLoad>? Launchers) : IPacket
{
    public PacketType Type => PacketType.Launcher;

    public int Count => Launchers?.Count ?? 0;

    /// <summary>When launcher <paramref name="itemId"/> is loaded (null: not one of the ship's).</summary>
    public long? ReadyMs(int itemId)
    {
        foreach (var launcher in Launchers ?? [])
            if (launcher.ItemId == itemId) return launcher.ReadyMs;
        return null;
    }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ReloadMs);
        writer.Put((byte)Math.Min(byte.MaxValue, Count));
        for (var i = 0; i < Count && i < byte.MaxValue; i++)
        {
            writer.Put(Launchers![i].ItemId);
            writer.Put(Launchers[i].ReadyMs);
        }
    }

    public static LauncherPacket Read(NetDataReader reader)
    {
        var reloadMs = reader.GetInt();
        var launchers = new LauncherLoad[reader.GetByte()];
        for (var i = 0; i < launchers.Length; i++) launchers[i] = new LauncherLoad(reader.GetInt(), reader.GetLong());
        return new LauncherPacket(reloadMs, launchers);
    }

    public bool Equals(LauncherPacket other) =>
        ReloadMs == other.ReloadMs && (Launchers ?? []).SequenceEqual(other.Launchers ?? []);

    public override int GetHashCode() => HashCode.Combine(ReloadMs, Count);
}
