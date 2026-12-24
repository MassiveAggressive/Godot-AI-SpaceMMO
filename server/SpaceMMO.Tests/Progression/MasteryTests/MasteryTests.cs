using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MasteryTests
{
    [Fact]
    public void Mastery_strengthens_every_copy_of_a_model_now_and_later()
    {
        var state = Hangars.Veteran(credits: 1_000_000).Without(SkillType.Laser, SkillType.ShipStarter);
        Assert.Equal(90, LoadoutMath.Compute(state).LaserDamageMin);
        Assert.Equal(3, Mastery.Add(state.Skills, ItemType.Laser1, Mastery.XpFor(3)));
        Assert.Equal(1.12f, Mastery.Factor(state.Skills, ItemType.Laser1));
        Assert.Equal(101, LoadoutMath.Compute(state).LaserDamageMin); // 45 → 50.4, twice

        HangarRules.BuyItem(state, ItemType.Laser1);
        HangarRules.Equip(state, state.Items[^1].Id);
        Assert.Equal(151, LoadoutMath.Compute(state).LaserDamageMin); // the new one too
        HangarRules.SellItem(state, state.Items[^1].Id);
        Assert.Equal(3, Mastery.Level(state.Skills, ItemType.Laser1)); // selling takes nothing with it
    }

    [Fact]
    public void A_new_model_starts_with_a_quarter_of_what_the_weaker_ones_learnt()
    {
        var skills = new SkillState();
        Assert.Equal(0, Mastery.Xp(skills, ItemType.Laser2));
        skills.Mastery[ItemType.Laser1] = 4000;
        skills.Mastery[ItemType.RocketLauncher1] = 100_000; // another line
        Assert.Equal(1000, Mastery.Xp(skills, ItemType.Laser2));
        Assert.Equal(2, Mastery.Level(skills, ItemType.Laser2));
        Assert.False(skills.Mastery.ContainsKey(ItemType.Laser2)); // not used yet
        Mastery.Add(skills, ItemType.Laser2, 1000);
        Assert.Equal(2000, skills.Mastery[ItemType.Laser2]);
        Assert.Equal(1500, Mastery.Xp(skills, ItemType.Laser3)); // (4000 + 2000) / 4
        Assert.Equal(4000, Mastery.Xp(skills, ItemType.Laser1)); // weaker ones get nothing back
    }

    [Fact]
    public void It_stops_at_the_last_level()
    {
        var skills = new SkillState();
        Assert.Equal(5, Mastery.Add(skills, ItemType.Laser1, 1e9));
        Assert.Equal(200_000, skills.Mastery[ItemType.Laser1]);
        Assert.Equal(0, Mastery.Add(skills, ItemType.Laser1, 10));
        Assert.Equal(0, Mastery.Add(skills, (ItemType)200, 10));
    }

    [Fact]
    public void Each_model_in_use_learns_by_its_share_of_the_damage()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        HangarRules.BuyItem(state, ItemType.Laser3);
        HangarRules.Equip(state, state.Items[^1].Id);
        var shares = LoadoutMath.ModelShares(state, state.ActiveItems);
        Assert.Equal(1f, shares.Values.Sum(), 3);
        Assert.True(shares[ItemType.Laser3] > shares[ItemType.Laser1] / 2);
        Assert.Equal(2, shares.Count);
    }

    [Fact]
    public void The_pets_level_follows_from_pet_control()
    {
        var state = Hangars.VeteranWithHelpers(credits: 1_000_000);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        for (var level = 0; level <= SkillCatalog.MaxLevel; level++)
        {
            state.Skills.Set(SkillType.PetControl, level);
            Assert.Equal(2 * level, state.PetLevel);
            Assert.Equal(PetCatalog.MaxHull(2 * level), PetCatalog.Stats(state, 30f).MaxHull);
            Assert.Equal(PetCatalog.MaxShield(2 * level), PetCatalog.Stats(state, 30f).MaxShield);
        }
        Assert.Equal((4, 3), (PetCatalog.LaserSlots(state.PetLevel), PetCatalog.ModuleSlots(state.PetLevel)));
        Assert.Contains("petin 2. modül slotu", Requirements.Unlocks(SkillType.PetControl, 2));
    }

    [Fact]
    public void Hangars_with_paid_upgrades_only_lose_the_levels()
    {
        var state = Hangars.Veteran(credits: 500).Without(SkillType.Laser, SkillType.ShipStarter);
        var json = HangarJson.Write(state).Replace($"\"SchemaVersion\":{HangarState.CurrentSchemaVersion}", "\"SchemaVersion\":5")
            .Replace("\"Type\":1", "\"Type\":1,\"Level\":4");
        var load = HangarJson.Load(json, credits: 500);
        Assert.False(load.Reset);
        Assert.NotEmpty(load.Losses); // so the old save is kept in the history
        Assert.Equal(state.Items.Count, load.State!.Items.Count);
        Assert.Equal(90, LoadoutMath.Compute(load.State).LaserDamageMin);
        Assert.Equal(state.Skills.Xp, load.State.Skills.Xp);
        Assert.Equal([ShipType.Starter], load.State.Ships.Select(owned => owned.Type));
    }
}
