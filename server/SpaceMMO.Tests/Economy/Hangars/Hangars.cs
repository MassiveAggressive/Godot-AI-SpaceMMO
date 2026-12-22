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

    /// <summary>Puts a skill right at a level.</summary>
    public static void Set(this SkillState skills, SkillType skill, int level) => skills.Xp[skill] = SkillCatalog.XpFor(skill, level);
}
