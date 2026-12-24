namespace SpaceMMO.Shared.Progression;

/// <summary>A skill at a level at least (level 0: only that the skill's line is open).</summary>
public readonly record struct Requirement(SkillType Skill, int Level);
