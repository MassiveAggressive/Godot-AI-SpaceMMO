namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Outcome of a hangar action: the error, or what it cost in any currency (<see cref="Spent"/>; negative amounts were
/// received), with <see cref="Reference"/> naming what was bought or sold, for the pilot's transaction log, and whether
/// the active ship's values changed.
/// </summary>
public readonly record struct HangarResult(HangarError Error, Payment Spent = default, string Reference = "",
    bool LoadoutChanged = false)
{
    public bool Ok => Error == HangarError.None;

    public static implicit operator HangarResult(HangarError error) => new(error);
}
