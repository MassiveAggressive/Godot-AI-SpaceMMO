namespace SpaceMMO.Shared.Account;

/// <summary>
/// <c>POST /game/ticket</c>: a short-lived, single-use game ticket and the zone server to show it to (in Hello):
/// the one hosting the pilot's map, as the map directory says. A new ticket is fetched for every connection,
/// reconnects included.
/// </summary>
public sealed record TicketResponse(string Ticket, string ZoneHost, int ZonePort);
