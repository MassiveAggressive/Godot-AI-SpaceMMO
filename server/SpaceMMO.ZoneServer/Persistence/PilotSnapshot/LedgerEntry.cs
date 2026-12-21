using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A line for the pilot's transaction log (<c>pilot_transactions</c>): what it was for and the change in each currency
/// (<paramref name="Change"/>: positive received, negative spent).
/// </summary>
public sealed record LedgerEntry(string Kind, Payment Change, string Reference);
