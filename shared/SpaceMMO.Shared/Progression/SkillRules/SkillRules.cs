using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Progression;

/// <summary>Earning skill points by deeds and spending them on skills (<see cref="SkillCatalog"/>).</summary>
public static class SkillRules
{
    /// <summary>Adds progress in a branch; every <see cref="SkillCatalog.ProgressPerPoint"/> of it is a point. Returns the points gained.</summary>
    public static int AddProgress(SkillState skills, SkillTree tree, int amount)
    {
        if (amount <= 0) return 0;
        var per = SkillCatalog.ProgressPerPoint(tree);
        var total = skills.ProgressIn(tree) + amount;
        var points = total / per;
        skills.Progress[tree] = total % per;
        if (points > 0) skills.Points[tree] = skills.PointsIn(tree) + points;
        return points;
    }

    /// <summary>Gives points of a branch outright (quest rewards).</summary>
    public static void GivePoints(SkillState skills, SkillTree tree, int points)
    {
        if (points > 0) skills.Points[tree] = skills.PointsIn(tree) + points;
    }

    /// <summary>Raises a skill a level with the points of its branch.</summary>
    public static HangarResult Learn(SkillState skills, SkillType skill)
    {
        if (!SkillCatalog.IsKnown(skill)) return HangarError.UnknownItem;
        var next = skills.Level(skill) + 1;
        if (next > SkillCatalog.MaxLevel) return HangarError.MaxLevel;
        var tree = SkillCatalog.Get(skill).Tree;
        var cost = SkillCatalog.Cost(next);
        if (skills.PointsIn(tree) < cost) return HangarError.NotEnoughSkillPoints;
        skills.Points[tree] = skills.PointsIn(tree) - cost;
        skills.Levels[skill] = next;
        return HangarError.None;
    }

    /// <summary>How much an NPC killed is worth to fighting: 1, a boss 4, an uber 8.</summary>
    public static int CombatWorth(ShipType npc) => ShipCatalog.RankOf(npc) switch
    {
        ShipRank.Boss => ShipCatalog.BossFactor,
        ShipRank.Uber => 2 * ShipCatalog.BossFactor,
        _ => 1,
    };
}
