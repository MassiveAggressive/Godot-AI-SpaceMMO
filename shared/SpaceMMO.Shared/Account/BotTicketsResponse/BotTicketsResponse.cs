namespace SpaceMMO.Shared.Account;

/// <summary>Tickets in the order of the requested names, each with the zone server hosting that bot's map.</summary>
public sealed record BotTicketsResponse(IReadOnlyList<BotTicket> Tickets);
