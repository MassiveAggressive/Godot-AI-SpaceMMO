namespace SpaceMMO.Shared.Protocol;

/// <summary>Reason carried by an <see cref="ErrorPacket"/>. Values are part of the protocol.</summary>
public enum ErrorCode : byte
{
    ProtocolMismatch = 1,
    InvalidName = 2,
    BadPacket = 3,
    /// <summary>The game ticket is missing, expired, forged or already used: log in again.</summary>
    InvalidTicket = 4,
    /// <summary>The same pilot connected again from somewhere else.</summary>
    LoggedInElsewhere = 5,
    /// <summary>The server could not load or save the pilot (database trouble).</summary>
    ServerError = 6,
    /// <summary>The pilot's map is on another zone server: get a new ticket from the account API, which knows where.</summary>
    WrongServer = 7,
}
