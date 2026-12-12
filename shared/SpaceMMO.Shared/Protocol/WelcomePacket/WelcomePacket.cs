using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client, answer to an accepted <see cref="HelloPacket"/>. <see cref="ServerTimeMs"/> gives the client
/// a first clock estimate before time sync round trips refine it.
/// </summary>
public readonly record struct WelcomePacket(int PlayerEntityId, int TickRate, long ServerTimeMs, string Message)
    : IPacket
{
    public PacketType Type => PacketType.Welcome;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(PlayerEntityId);
        writer.Put(TickRate);
        writer.Put(ServerTimeMs);
        writer.Put(Message);
    }

    public static WelcomePacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetLong(), reader.GetString());
}
