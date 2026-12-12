namespace SpaceMMO.Data;

/// <summary>What a valid game ticket says: who connects, as which pilot. <see cref="TicketId"/> is unique per ticket.</summary>
public sealed record GameTicket(long AccountId, long PilotId, string PilotName, string TicketId, DateTimeOffset ExpiresAt);
