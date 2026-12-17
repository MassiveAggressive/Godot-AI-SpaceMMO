namespace SpaceMMO.Data;

/// <summary>
/// What a valid game ticket says: who connects, as which pilot. <see cref="TicketId"/> is unique per ticket.
/// <see cref="Handover"/> is set on every ticket a zone server issues: the player moves on, it does not log in anew.
/// <see cref="Carry"/> is set only on those: what the zone server kept of the player in memory and not in the
/// database (damage, cooldowns, effects), as the zone server wrote it (opaque here; signed with the ticket, so the
/// client cannot change it). The account API's tickets leave it null: a fresh login (fully repaired, all ready).
/// </summary>
public sealed record GameTicket(long AccountId, long PilotId, string PilotName, string TicketId, DateTimeOffset ExpiresAt,
    bool Handover = false, string? Carry = null);
