using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Outcome of a hangar action: the error, or what it cost in any currency (<see cref="Spent"/>; negative amounts were
/// received), with <see cref="Reference"/> naming what was bought or sold, for the pilot's transaction log, and whether
/// the active ship's values changed. <see cref="Missing"/>: the skill it asks for (<see cref="HangarError.SkillTooLow"/>).
/// </summary>
public readonly record struct HangarResult(HangarError Error, Payment Spent = default, string Reference = "",
    bool LoadoutChanged = false, Requirement Missing = default)
{
    public bool Ok => Error == HangarError.None;

    public static implicit operator HangarResult(HangarError error) => new(error);
}
