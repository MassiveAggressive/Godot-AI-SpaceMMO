namespace SpaceMMO.Data;

/// <summary>
/// The pilot's transaction log: every purchase, sale, upgrade and reward, whatever it was paid or paid out in, with
/// the change in each currency (<see cref="Credits"/>, <see cref="Eter"/>, <see cref="Energy"/>; zero where it did not
/// change). Balances can be explained from it (bugs, cheaters) and a lost hangar can be rebuilt from it. Frequent
/// small rewards are summed per save into one row.
/// </summary>
public sealed class PilotTransaction
{
    public long Id { get; set; }
    public long PilotId { get; set; }

    /// <summary>What it was for, e.g. <see cref="PilotTransactionKinds.Purchase"/>.</summary>
    public required string Kind { get; set; }

    /// <summary>Change in credits (negative for spending).</summary>
    public long Credits { get; set; }

    /// <summary>Change in Eter (negative for spending).</summary>
    public long Eter { get; set; }

    /// <summary>Change in Energy, the pirates' currency (negative for spending).</summary>
    public long Energy { get; set; }

    /// <summary>What was bought or sold, e.g. "item:Laser4:5", or a detail such as "12 kills".</summary>
    public string? Reference { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
