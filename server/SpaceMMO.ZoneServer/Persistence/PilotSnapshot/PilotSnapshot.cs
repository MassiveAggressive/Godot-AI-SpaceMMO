using System.Numerics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pilot's progress at one moment, queued for saving: the new totals, the hangar as JSON and the credit ledger
/// lines since the previous save.
/// </summary>
public sealed record PilotSnapshot(long PilotId, long Xp, long Credits, Vector2 Position, string Hangar,
    IReadOnlyList<CreditEntry> Ledger);
