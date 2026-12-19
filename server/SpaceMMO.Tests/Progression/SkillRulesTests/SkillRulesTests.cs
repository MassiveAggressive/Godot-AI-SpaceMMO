using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class SkillRulesTests
{
    [Fact]
    public void Progress_turns_into_points_of_its_branch_and_points_buy_levels()
    {
        var skills = new SkillState();
        var per = SkillCatalog.ProgressPerPoint(SkillTree.Combat);
        Assert.Equal(0, SkillRules.AddProgress(skills, SkillTree.Combat, per - 1));
        Assert.Equal(2, SkillRules.AddProgress(skills, SkillTree.Combat, per + 1));
        Assert.Equal(2, skills.PointsIn(SkillTree.Combat));
        Assert.Equal(0, skills.ProgressIn(SkillTree.Combat));
        Assert.Equal(0, skills.PointsIn(SkillTree.Mining));

        // Level n costs n points: two points buy levels 1 (1) and then not 2 (2).
        Assert.True(SkillRules.Learn(skills, SkillType.LaserAccuracy).Ok);
        Assert.Equal(HangarError.NotEnoughSkillPoints, SkillRules.Learn(skills, SkillType.LaserAccuracy).Error);
        Assert.Equal(HangarError.NotEnoughSkillPoints, SkillRules.Learn(skills, SkillType.CrystalYield).Error); // other branch
        SkillRules.GivePoints(skills, SkillTree.Combat, 100);
        for (var level = 2; level <= SkillCatalog.MaxLevel; level++) Assert.True(SkillRules.Learn(skills, SkillType.LaserAccuracy).Ok);
        Assert.Equal(HangarError.MaxLevel, SkillRules.Learn(skills, SkillType.LaserAccuracy).Error);
        Assert.Equal(SkillCatalog.MaxLevel, skills.Level(SkillType.LaserAccuracy));
    }

    [Fact]
    public void Accuracy_takes_misses_away_until_none_are_left_at_the_top()
    {
        Assert.Equal(0.85f, SkillCatalog.HitChance(0.85f, 0), 4);
        Assert.Equal(0.88f, SkillCatalog.HitChance(0.85f, 1), 4);
        Assert.Equal(1f, SkillCatalog.HitChance(0.85f, SkillCatalog.MaxLevel), 4);
        Assert.Equal(1f, SkillCatalog.HitChance(SkillCatalog.RocketHitChance, SkillCatalog.MaxLevel), 4);
    }

    [Fact]
    public void Yield_adds_ten_percent_a_level_and_engineering_makes_upgrades_cheaper()
    {
        var random = new Random(1);
        Assert.Equal(10, SkillCatalog.Yield(10, 0, random));
        Assert.Equal(15, SkillCatalog.Yield(10, 5, random));
        var total = Enumerable.Range(0, 1000).Sum(_ => SkillCatalog.Yield(1, 3, random));
        Assert.InRange(total, 1250, 1350); // 1.3 on average

        var state = HangarState.CreateStarter(credits: 1_000_000);
        var item = state.Items[0];
        var full = HangarRules.UpgradeCost(item, state);
        state.Skills.Levels[SkillType.ItemEngineering] = 5;
        Assert.Equal((long)Math.Round(full * 0.6), HangarRules.UpgradeCost(item, state));
        var before = state.Credits;
        Assert.True(HangarRules.Upgrade(state, item.Id).Ok);
        Assert.Equal((long)Math.Round(full * 0.6), before - state.Credits);
        Assert.Equal(1, state.Skills.ProgressIn(SkillTree.Engineering)); // every upgrade counts
    }

    [Fact]
    public void Npc_worth_grows_with_rank()
    {
        Assert.Equal(1, SkillRules.CombatWorth(ShipType.Ikarus));
        Assert.Equal(4, SkillRules.CombatWorth(ShipCatalog.Of(ShipType.Ikarus, ShipRank.Boss)));
        Assert.Equal(8, SkillRules.CombatWorth(ShipCatalog.Of(ShipType.Ikarus, ShipRank.Uber)));
    }
}
