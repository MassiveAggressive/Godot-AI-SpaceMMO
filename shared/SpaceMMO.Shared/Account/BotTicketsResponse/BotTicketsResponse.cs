namespace SpaceMMO.Shared.Account;

/// <summary>Tickets in the order of the requested names, and the zone server to use them on.</summary>
public sealed record BotTicketsResponse(IReadOnlyList<string> Tickets, string ZoneHost, int ZonePort);
