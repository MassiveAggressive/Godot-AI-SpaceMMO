namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Outcome of a hangar action: the error, or what it cost (<see cref="CreditsSpent"/>, for the credit ledger, with
/// <see cref="Reference"/> naming what was bought) and whether the active ship's values changed.
/// </summary>
public readonly record struct HangarResult(HangarError Error, long CreditsSpent = 0, string Reference = "",
    bool LoadoutChanged = false)
{
    public bool Ok => Error == HangarError.None;

    public static implicit operator HangarResult(HangarError error) => new(error);
}
