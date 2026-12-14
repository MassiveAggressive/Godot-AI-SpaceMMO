namespace SpaceMMO.Data;

/// <summary>
/// What a valid game ticket says: who connects, as which pilot. <see cref="TicketId"/> is unique per ticket.
/// <see cref="Hull"/> and <see cref="Shield"/> are set only on tickets a zone server issues when it hands a player
/// over to another one (the ship keeps its damage); the account API's tickets leave them null (fully repaired).
/// <see cref="Handover"/> is set on every ticket a zone server issues: the player moves on, it does not log in anew.
/// <see cref="SellUnlocked"/> carries an unlocked sell lock over to the next server (same session).
/// </summary>
public sealed record GameTicket(long AccountId, long PilotId, string PilotName, string TicketId, DateTimeOffset ExpiresAt,
    int? Hull = null, int? Shield = null, bool Handover = false, bool SellUnlocked = false);
