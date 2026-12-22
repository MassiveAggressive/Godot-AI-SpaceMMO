using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

/// <summary>Hangars tests start from.</summary>
internal static class Hangars
{
    /// <summary>
    /// The starter ship with two LZ-1 (a weapon slot free) of a pilot who may use everything: every line open, every
    /// skill at the top.
    /// </summary>
    public static HangarState Veteran(long credits = 0)
    {
        var state = HangarState.CreateStarter(credits);
        state.Items.RemoveAt(state.Items.Count - 1);
        state.NextItemId--;
        state.Skills.Lines = Enum.GetValues<SkillLine>().Where(line => line != SkillLine.Open).ToList();
        foreach (var skill in SkillCatalog.All) state.Skills.Xp[skill] = SkillCatalog.XpFor(skill, SkillCatalog.MaxLevel);
        return state;
    }

    /// <summary>Takes the levels of these skills away, for tests that count with the plain values.</summary>
    public static HangarState Without(this HangarState state, params SkillType[] skills)
    {
        foreach (var skill in skills) state.Skills.Xp.Remove(skill);
        return state;
    }

    /// <summary>What the pilot's skills multiply a value of the ship flown by.</summary>
    public static float Bonus(this HangarState state, BonusKind kind) => 1f + SkillBonuses.Total(state.Skills, kind, state.ActiveShip);

    /// <summary>Puts a skill right at a level.</summary>
    public static void Set(this SkillState skills, SkillType skill, int level) => skills.Xp[skill] = SkillCatalog.XpFor(skill, level);
}
