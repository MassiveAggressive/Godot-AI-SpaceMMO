using LiteNetLib.Utils;
using SpaceMMO.Shared.Net;

namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// Client -> server, first packet after connecting. <see cref="Ticket"/> is the game ticket from the account API;
/// the zone server checks its signature itself and learns from it which pilot this is.
/// </summary>
public readonly record struct HelloPacket(int ProtocolVersion, string Ticket) : IPacket
{
    public PacketType Type => PacketType.Hello;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ProtocolVersion);
        writer.Put(Ticket);
    }

    public static HelloPacket Read(NetDataReader reader) =>
        new(reader.GetInt(), reader.GetString(NetConfig.MaxTicketLength));
}
