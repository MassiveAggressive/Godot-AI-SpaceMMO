using System.Numerics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A pilot's progress at one moment, queued for saving: the new totals, where it is (map and position), the hangar
/// as JSON and the credit ledger lines since the previous save.
/// </summary>
public sealed record PilotSnapshot(long PilotId, long Xp, long Credits, int MapId, Vector2 Position, string Hangar,
    IReadOnlyList<CreditEntry> Ledger);
