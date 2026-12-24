namespace SpaceMMO.Shared.Progression;

/// <summary>One thing each level of a skill improves, by <paramref name="Percent"/> of the plain value.</summary>
public readonly record struct SkillBonus(BonusKind Kind, int Percent);
