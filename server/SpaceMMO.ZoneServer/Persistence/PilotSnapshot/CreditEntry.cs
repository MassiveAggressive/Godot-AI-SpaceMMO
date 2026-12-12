namespace SpaceMMO.ZoneServer;

/// <summary>A line for the credit ledger (<c>credit_transactions</c>): what changed the credits and by how much.</summary>
public sealed record CreditEntry(string Kind, long Credits, string Reference);
