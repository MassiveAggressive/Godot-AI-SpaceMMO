namespace SpaceMMO.Shared.Protocol;

/// <summary>Reason carried by an <see cref="ErrorPacket"/>. Values are part of the protocol.</summary>
public enum ErrorCode : byte
{
    ProtocolMismatch = 1,
    InvalidName = 2,
    BadPacket = 3,
}
