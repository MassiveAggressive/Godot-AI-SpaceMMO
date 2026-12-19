namespace SpaceMMO.Shared.Net;

/// <summary>
/// Network constants that the client and the servers must agree on.
/// </summary>
public static class NetConfig
{
    /// <summary>Default UDP port of a zone server.</summary>
    public const int DefaultZonePort = 7777;

    /// <summary>
    /// Key checked when a connection is requested. It only filters out stray traffic; it is not security
    /// (players are authenticated by the game ticket from Phase 4 on).
    /// </summary>
    public const string ConnectionKey = "SpaceMMO";

    /// <summary>
    /// Bumped whenever a packet changes. The server rejects a client whose version differs.
    /// </summary>
    public const int ProtocolVersion = 29;

    /// <summary>Simulation ticks per second on the zone server.</summary>
    public const int TickRate = 20;

    public const int MinPlayerNameLength = 3;
    public const int MaxPlayerNameLength = 16;

    /// <summary>Longest game ticket a Hello may carry (a signed JWT is a few hundred characters).</summary>
    public const int MaxTicketLength = 2048;

    /// <summary>Account API address for local development.</summary>
    public const string DefaultAccountApiUrl = "http://localhost:5080";
}
