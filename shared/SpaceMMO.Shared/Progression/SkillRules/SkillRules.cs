using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Progression;

/// <summary>Adding XP to skills (<see cref="SkillCatalog"/>): earned by use, or free XP the pilot puts where it likes.</summary>
public static class SkillRules
{
    /// <summary>
    /// Adds XP to a skill that can learn (<see cref="Requirements.CanLearn"/>), up to what its last level needs. Returns
    /// how many levels it rose.
    /// </summary>
    public static int AddXp(SkillState skills, SkillType skill, double amount)
    {
        if (!(amount > 0) || !Requirements.CanLearn(skills, skill)) return 0;
        var before = skills.Level(skill);
        // Rounded so saved numbers stay short; hits are worth thousandths at least.
        skills.Xp[skill] = Math.Round(Math.Min(skills.XpIn(skill) + amount, SkillCatalog.XpFor(skill, SkillCatalog.MaxLevel)), 4);
        return skills.Level(skill) - before;
    }

    /// <summary>
    /// Puts <paramref name="amount"/> of the free XP into an open skill (no more than it still needs). The ship flown
    /// gets no share of it.
    /// </summary>
    public static HangarResult Invest(HangarState state, SkillType skill, int amount)
    {
        var skills = state.Skills;
        if (!SkillCatalog.IsKnown(skill)) return HangarError.UnknownItem;
        if (!Requirements.CanLearn(skills, skill)) return HangarError.SkillClosed;
        var room = SkillCatalog.XpFor(skill, SkillCatalog.MaxLevel) - skills.XpIn(skill);
        if (room <= 0) return HangarError.MaxLevel;
        if (amount < 1) return HangarError.InvalidCount;
        if (skills.FreeXp < amount) return HangarError.NotEnoughFreeXp;
        var put = Math.Min(amount, room);
        skills.FreeXp = Math.Round(skills.FreeXp - put, 4);
        var rose = AddXp(skills, skill, put) > 0;
        if (rose) QuestRules.CheckSkills(state);
        return new HangarResult(HangarError.None, LoadoutChanged: rose); // more may work now: items, drones
    }

    /// <summary>
    /// For testing (development servers): takes up to <paramref name="amount"/> XP back out of a skill into the free XP,
    /// however it got there; its level may fall, and what needed it stops working.
    /// </summary>
    public static HangarResult TakeBack(HangarState state, SkillType skill, int amount)
    {
        if (!SkillCatalog.IsKnown(skill)) return HangarError.UnknownItem;
        if (amount < 1) return HangarError.InvalidCount;
        return TakeBack(state, [skill], amount);
    }

    /// <summary>For testing (development servers): takes all the XP of every skill back into the free XP.</summary>
    public static HangarResult TakeBackAll(HangarState state) => TakeBack(state, state.Skills.Xp.Keys.ToList(), double.MaxValue);

    private static HangarResult TakeBack(HangarState state, IReadOnlyList<SkillType> from, double amount)
    {
        var skills = state.Skills;
        var fell = false;
        foreach (var skill in from)
        {
            var before = skills.Level(skill);
            var taken = Math.Min(amount, skills.XpIn(skill));
            var left = Math.Round(skills.XpIn(skill) - taken, 4);
            if (left > 0) skills.Xp[skill] = left;
            else skills.Xp.Remove(skill);
            skills.FreeXp = Math.Round(skills.FreeXp + taken, 4);
            fell |= skills.Level(skill) < before;
        }
        if (fell) state.Pet?.TrimModules(state.PetLevel);
        return new HangarResult(HangarError.None, LoadoutChanged: fell);
    }
}
