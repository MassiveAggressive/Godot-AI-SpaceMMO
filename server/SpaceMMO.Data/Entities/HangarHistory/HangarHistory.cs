namespace SpaceMMO.Data;

/// <summary>
/// An earlier state of a pilot's hangar (<see cref="Pilot.Hangar"/> and <see cref="Pilot.Credits"/>), kept so that a
/// hangar spoilt by a bug or by an older server can be put back (<c>/dev/hangar-restore</c>, the editor panel). A copy
/// is taken when a save changes what the pilot owns (<see cref="HangarHistoryReasons.Save"/>: the state before it),
/// when a load meets data the server cannot keep (<see cref="HangarHistoryReasons.LoadLoss"/>) and before a restore
/// (<see cref="HangarHistoryReasons.Restore"/>). Old copies are pruned (<see cref="HangarHistoryRules"/>).
/// </summary>
public sealed class HangarHistory
{
    public long Id { get; set; }
    public long PilotId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Why the copy was taken (<see cref="HangarHistoryReasons"/>).</summary>
    public required string Reason { get; set; }

    /// <summary>The save format of <see cref="Hangar"/> (its <c>SchemaVersion</c>; 0 for hangars from before versions).</summary>
    public int SchemaVersion { get; set; }

    /// <summary>The process that took the copy (a zone server's id, or "api").</summary>
    public required string ServerId { get; set; }

    public long Credits { get; set; }

    /// <summary>The hangar as it was, JSON (<c>jsonb</c>).</summary>
    public required string Hangar { get; set; }
}
