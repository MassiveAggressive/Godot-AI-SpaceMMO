using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Server -> client: the pilot is now on a map another zone server hosts. The client closes this connection and
/// joins <see cref="Host"/>:<see cref="Port"/> with <see cref="Ticket"/> (signed by this server, single use, valid
/// for a minute). If that fails it reconnects the usual way, through the account API.
/// </summary>
public readonly record struct TransferPacket(string Host, int Port, string Ticket) : IPacket
{
    public PacketType Type => PacketType.Transfer;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(Host);
        writer.Put(Port);
        writer.Put(Ticket);
    }

    public static TransferPacket Read(NetDataReader reader) =>
        new(reader.GetString(256), reader.GetInt(), reader.GetString(Net.NetConfig.MaxTicketLength));
}
