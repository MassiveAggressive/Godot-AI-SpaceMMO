using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

/// <summary>What skill levels improve (<see cref="SkillBonuses"/>) in the ship's values.</summary>
public class SkillBonusesTests
{
    private static HangarState Fresh() => HangarState.CreateStarter(100_000_000);

    [Fact]
    public void Without_levels_a_ship_is_as_the_catalog_says()
    {
        var plain = ShipCatalog.Get(ShipType.Starter);
        var stats = LoadoutMath.Compute(Fresh());
        Assert.Equal((plain.MaxHull, plain.MaxShield, plain.Speed, plain.LaserRange), (stats.MaxHull, stats.MaxShield, stats.Speed, stats.LaserRange));
        Assert.Equal(plain.HitChance, stats.HitChance, 4);
        Assert.Equal(3 * ItemCatalog.Get(ItemType.Laser1).DamageMin, stats.LaserDamageMin);
    }

    [Fact]
    public void Each_skill_improves_its_own_value()
    {
        var plain = LoadoutMath.Compute(Fresh());
        ShipStats With(SkillType skill, int level)
        {
            var state = Fresh();
            state.Skills.Set(skill, level);
            return LoadoutMath.Compute(state);
        }
        Assert.Equal(plain.LaserDamageMin * 1.1, With(SkillType.Laser, 5).LaserDamageMin, 0.51);
        Assert.Equal(plain.LaserRange * 1.15f, With(SkillType.Marksman, 5).LaserRange, 2);
        Assert.Equal(1 - (1 - plain.HitChance) * 0.6f, With(SkillType.FireControl, 2).HitChance, 4);
        Assert.Equal(1f, With(SkillType.FireControl, 5).HitChance, 4);
        Assert.Equal(plain.MaxShield * 1.15, With(SkillType.Shield, 5).MaxShield, 0.51);
        Assert.Equal(plain.MaxHull * 1.1, With(SkillType.HullStrength, 5).MaxHull, 0.51);
    }

    [Fact]
    public void A_ship_skill_counts_only_on_its_ship_and_adds_to_the_others()
    {
        var state = Fresh();
        state.Skills.Set(SkillType.Laser, 5);
        state.Skills.Set(SkillType.ShipStarter, 5);
        Assert.Equal(0.2f, SkillBonuses.Total(state.Skills, BonusKind.LaserDamage, ShipType.Starter), 4);
        Assert.Equal(0.1f, SkillBonuses.Total(state.Skills, BonusKind.LaserDamage, ShipType.Lancer), 4);
        Assert.Equal(0.1f, SkillBonuses.Total(state.Skills, BonusKind.LaserDamage, ShipType.Pet), 4);
    }

    [Fact]
    public void A_drone_skill_strengthens_only_the_lasers_on_its_drones()
    {
        var state = Fresh().FlyBastion();
        state.Skills.Lines = [SkillLine.Drones];
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyItem(state, ItemType.Laser1);
        Assert.True(HangarRules.EquipDrone(state, state.Items[^1].Id, state.Drones[0].Id).Ok);
        state.Skills.Set(SkillType.DroneSpark, 5);
        var one = ItemCatalog.Get(ItemType.Laser1).DamageMin;
        Assert.Equal(3 * one + one * 1.1, LoadoutMath.Compute(state).LaserDamageMin, 0.51);
        Assert.True(LoadoutMath.DroneShares(state)[DroneType.Spark] > 0.25f);
    }

    [Fact]
    public void Launchers_load_faster_and_their_rockets_hit_harder()
    {
        var state = Fresh();
        state.Skills.Lines = [SkillLine.Launchers];
        HangarRules.Unequip(state, state.Items[0].Id);
        HangarRules.BuyItem(state, ItemType.RocketLauncher1);
        Assert.True(HangarRules.Equip(state, state.Items[^1].Id).Ok);
        var plainMs = ItemCatalog.Get(ItemType.RocketLauncher1).ReloadMs;
        float plain = AmmoCatalog.Get(AmmoType.Rocket1).Damage;
        Assert.Equal(plainMs, LoadoutMath.LauncherReloadMs(state));
        Assert.Equal(plain, LoadoutMath.RocketDamage(state, AmmoType.Rocket1, ItemType.RocketLauncher1), 2);
        state.Skills.Set(SkillType.Launcher, 5);
        state.Skills.Set(SkillType.QuickLoading, 5);
        Assert.Equal(plainMs / 1.15, LoadoutMath.LauncherReloadMs(state), 1.0);
        Assert.Equal(plain * 1.15f, LoadoutMath.RocketDamage(state, AmmoType.Rocket1, ItemType.RocketLauncher1), 1);
    }

    [Fact]
    public void Every_skill_opens_or_improves_something_and_tells_it()
    {
        foreach (var skill in SkillCatalog.All)
        {
            var opens = Enumerable.Range(1, SkillCatalog.MaxLevel).Any(level => Requirements.Unlocks(skill, level).Count > 0);
            Assert.True(opens || SkillBonuses.Of(skill).Count > 0, skill.ToString());
            foreach (var bonus in SkillBonuses.Of(skill)) Assert.Contains(bonus.Kind == BonusKind.JobSlots ? "3 üretim" : $"%{bonus.Percent * 3}", SkillBonuses.Text(skill, 3));
        }
        Assert.Equal("+%4 lazer hasarı, +%4 hız", SkillBonuses.Text(SkillType.ShipStarter, 2));
    }

    [Fact]
    public void Support_skills_learn_only_once_their_main_skill_is_far_enough()
    {
        var skills = new SkillState();
        Assert.False(Requirements.CanLearn(skills, SkillType.FireControl));
        SkillRules.AddXp(skills, SkillType.FireControl, 1000);
        Assert.Equal(0, skills.XpIn(SkillType.FireControl));
        skills.Set(SkillType.Laser, 1);
        Assert.True(Requirements.CanLearn(skills, SkillType.FireControl));
        Assert.False(Requirements.CanLearn(skills, SkillType.Marksman));
        skills.Set(SkillType.Launcher, 5);
        Assert.False(Requirements.CanLearn(skills, SkillType.Guidance)); // the line is closed
        Assert.Equal(11, SkillCatalog.All.Count(skill => SkillCatalog.Get(skill).Kind == SkillKind.Support));
    }
}
