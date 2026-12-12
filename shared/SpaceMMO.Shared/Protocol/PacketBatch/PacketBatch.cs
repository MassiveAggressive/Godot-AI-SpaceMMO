using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Several server packets in one message, so a client gets one message per tick instead of one per event.
/// Layout: the <see cref="PacketType.Batch"/> byte, then whole packets (type byte and body) back to back until the
/// end of the message. Nothing else marks where a packet ends: every packet reads exactly what it wrote.
/// </summary>
public static class PacketBatch
{
    /// <summary>Clears <paramref name="writer"/> and starts a batch in it.</summary>
    public static void Begin(NetDataWriter writer)
    {
        writer.Reset();
        writer.Put((byte)PacketType.Batch);
    }

    public static void Append<T>(NetDataWriter writer, in T packet) where T : IPacket
    {
        writer.Put((byte)packet.Type);
        packet.Serialize(writer);
    }

    /// <summary>Appends a packet already written by <see cref="PacketIO.Write{T}"/> (to share one encoding).</summary>
    public static void AppendWritten(NetDataWriter batch, NetDataWriter written) =>
        batch.Put(written.Data, 0, written.Length);
}
