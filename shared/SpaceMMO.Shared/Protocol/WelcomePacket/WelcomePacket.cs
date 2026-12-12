using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>Server -> client, answer to an accepted <see cref="HelloPacket"/>.</summary>
public readonly record struct WelcomePacket(int PlayerId, int TickRate, string Message) : IPacket
{
    public PacketType Type => PacketType.Welcome;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(PlayerId);
        writer.Put(TickRate);
        writer.Put(Message);
    }

    public static WelcomePacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetInt(), reader.GetString());
}
