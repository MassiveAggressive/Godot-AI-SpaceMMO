namespace SpaceMMO.Shared.Progression;

/// <summary>
/// A skill: its name, group and kind, the line it belongs to, how much more XP it needs than the plain thresholds
/// (<paramref name="Difficulty"/>, <see cref="SkillCatalog.XpFor"/>) and what it learns from, in words.
/// </summary>
public sealed record SkillStats(string Name, SkillGroup Group, SkillKind Kind, SkillLine Line, double Difficulty, string Earned);
