namespace SpaceMMO.Shared.Protocol;

/// <summary>
/// First byte of every packet. Values are part of the protocol: never reuse or renumber one,
/// only add new ones (and bump <see cref="Net.NetConfig.ProtocolVersion"/>).
/// </summary>
public enum PacketType : byte
{
    // Client -> server: 1..99
    Hello = 1,

    // Server -> client: 100..199
    Welcome = 100,
    Error = 101,
}
