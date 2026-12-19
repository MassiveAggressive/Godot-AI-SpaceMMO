namespace SpaceMMO.Shared.Progression;

/// <summary>A skill's name, its branch and what each level does.</summary>
public sealed record SkillStats(string Name, SkillTree Tree, string Effect);
