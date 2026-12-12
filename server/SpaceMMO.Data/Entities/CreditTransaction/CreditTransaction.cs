namespace SpaceMMO.Data;

/// <summary>
/// Audit log of credit changes: every change to <see cref="Pilot.Credits"/> has a row here, so balances can be
/// explained (bugs, cheaters). Frequent small rewards are summed per save into one row.
/// </summary>
public sealed class CreditTransaction
{
    public long Id { get; set; }
    public long PilotId { get; set; }

    /// <summary>What it was for, e.g. <see cref="CreditTransactionKinds.NpcRewards"/>.</summary>
    public required string Kind { get; set; }

    /// <summary>Change in credits (negative for spending).</summary>
    public long Credits { get; set; }

    /// <summary>Free-form detail, e.g. "12 kills".</summary>
    public string? Reference { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
