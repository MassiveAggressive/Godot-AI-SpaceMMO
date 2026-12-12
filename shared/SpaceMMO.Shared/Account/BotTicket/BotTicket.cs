namespace SpaceMMO.Shared.Account;

/// <summary>
/// One bot's game ticket and the zone server to show it to. <see cref="ZoneHost"/> is empty when no running zone
/// server hosts the bot's map.
/// </summary>
public sealed record BotTicket(string Ticket, string ZoneHost, int ZonePort);
