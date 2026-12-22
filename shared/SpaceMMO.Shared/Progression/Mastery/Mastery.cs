using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// Model mastery: how well the pilot knows an item model (0..5). It rises by using the model and strengthens every copy
/// of it the pilot has, now or later; selling a copy loses nothing. A model not used yet starts with a share of what the
/// pilot learnt with the weaker models of its line. Kept in <see cref="SkillState.Mastery"/>.
/// </summary>
public static class Mastery
{
    public const int MaxLevel = SkillCatalog.MaxLevel;
    /// <summary>Its thresholds against those of a main skill.</summary>
    public const double Difficulty = 0.5;
    /// <summary>What each level adds to the model's damage.</summary>
    public const float Bonus = 0.04f;
    /// <summary>The share of the weaker models' XP a model starts with.</summary>
    public const double InheritedShare = 0.25;

    /// <summary>XP in all for a level (0 for level 0).</summary>
    public static double XpFor(int level) => SkillCatalog.Threshold(level) * Difficulty;

    public static int LevelAt(double xp)
    {
        var level = 0;
        while (level < MaxLevel && xp >= XpFor(level + 1)) level++;
        return level;
    }

    /// <summary>The XP of a model: what it earned, or what it would start with.</summary>
    public static double Xp(SkillState skills, ItemType type)
    {
        if (skills.Mastery.TryGetValue(type, out var own)) return own;
        var learnt = 0.0;
        foreach (var weaker in ItemCatalog.In(ItemCatalog.Get(type).Category))
        {
            if (weaker == type) break; // the catalog lists a line from its weakest model up
            learnt += skills.Mastery.GetValueOrDefault(weaker);
        }
        return Math.Round(Math.Min(learnt * InheritedShare, XpFor(MaxLevel)), 4);
    }

    public static int Level(SkillState skills, ItemType type) => LevelAt(Xp(skills, type));

    /// <summary>What the pilot's mastery multiplies the model's damage by.</summary>
    public static float Factor(SkillState skills, ItemType type) => FactorAt(Level(skills, type));

    public static float FactorAt(int level) => 1f + Bonus * level;

    /// <summary>Adds XP to a model; returns how many levels it rose.</summary>
    public static int Add(SkillState skills, ItemType type, double amount)
    {
        if (!(amount > 0) || !ItemCatalog.IsKnown(type)) return 0;
        var before = Xp(skills, type);
        var after = Math.Round(Math.Min(before + amount, XpFor(MaxLevel)), 4);
        skills.Mastery[type] = after;
        return LevelAt(after) - LevelAt(before);
    }
}
