using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class SkillRulesTests
{
    [Fact]
    public void Levels_come_on_their_own_at_the_thresholds_and_stop_at_five()
    {
        var skills = new SkillState();
        Assert.Equal(0, SkillRules.AddXp(skills, SkillType.Laser, 249.5));
        Assert.Equal(0, skills.Level(SkillType.Laser));
        Assert.Equal(1, SkillRules.AddXp(skills, SkillType.Laser, 0.5));
        Assert.Equal(1, skills.Level(SkillType.Laser));
        Assert.Equal(2, SkillRules.AddXp(skills, SkillType.Laser, 12_000)); // two levels at once
        Assert.Equal(3, skills.Level(SkillType.Laser));
        Assert.Equal(2, SkillRules.AddXp(skills, SkillType.Laser, 9_999_999));
        Assert.Equal(400_000, skills.XpIn(SkillType.Laser)); // no more than the last level needs
        Assert.Equal(0, SkillRules.AddXp(skills, SkillType.Laser, 100));
        Assert.Equal(0, SkillRules.AddXp(skills, SkillType.Laser, -5));
        Assert.Equal(400_000, skills.XpIn(SkillType.Laser));
    }

    [Fact]
    public void Difficulty_stretches_the_thresholds()
    {
        Assert.Equal(125, SkillCatalog.XpFor(SkillType.ShipStarter, 1));
        Assert.Equal(750, SkillCatalog.XpFor(SkillType.ShipStarter, 2));
        Assert.Equal(8 * 400_000, SkillCatalog.XpFor(SkillType.ShipAdmiral, 5));
        Assert.Equal(0, SkillCatalog.XpFor(SkillType.Laser, 0));
    }

    [Fact]
    public void Closed_lines_and_ships_not_opened_yet_learn_nothing()
    {
        var skills = new SkillState();
        SkillRules.AddXp(skills, SkillType.Launcher, 5000);
        SkillRules.AddXp(skills, SkillType.DroneControl, 5000);
        SkillRules.AddXp(skills, SkillType.ShipLancer, 5000);
        Assert.Empty(skills.Xp);

        skills.Lines.Add(SkillLine.Launchers);
        Assert.Equal(2, SkillRules.AddXp(skills, SkillType.Launcher, 1500));
        skills.Set(SkillType.ShipStarter, 2);
        Assert.Equal(1, SkillRules.AddXp(skills, SkillType.ShipLancer, 250));
    }

    [Fact]
    public void Free_xp_goes_into_open_skills_only_and_never_too_much()
    {
        var state = HangarState.CreateStarter();
        state.Skills.FreeXp = 500;
        Assert.Equal(HangarError.SkillClosed, SkillRules.Invest(state, SkillType.Launcher, 100).Error);
        Assert.Equal(HangarError.SkillClosed, SkillRules.Invest(state, SkillType.ShipTitan, 100).Error);
        Assert.Equal(HangarError.NotEnoughFreeXp, SkillRules.Invest(state, SkillType.Laser, 501).Error);
        Assert.Equal(HangarError.InvalidCount, SkillRules.Invest(state, SkillType.Laser, 0).Error);
        Assert.Equal(HangarError.InvalidCount, SkillRules.Invest(state, SkillType.Laser, -10).Error);
        Assert.Equal(HangarError.UnknownItem, SkillRules.Invest(state, (SkillType)1, 10).Error);

        Assert.False(SkillRules.Invest(state, SkillType.Laser, 100).LoadoutChanged);
        Assert.True(SkillRules.Invest(state, SkillType.Laser, 150).LoadoutChanged); // a level: more may work now
        Assert.Equal(1, state.Skills.Level(SkillType.Laser));
        Assert.Equal(250, state.Skills.FreeXp);
        Assert.Equal(0, state.Skills.XpIn(SkillType.ShipStarter)); // the ship flown gets no share

        state.Skills.Xp[SkillType.Laser] = 399_900;
        Assert.True(SkillRules.Invest(state, SkillType.Laser, 250).Ok);
        Assert.Equal(150, state.Skills.FreeXp); // only what was still needed
        Assert.Equal(HangarError.MaxLevel, SkillRules.Invest(state, SkillType.Laser, 10).Error);
    }

    [Fact]
    public void Broken_saves_are_brought_into_range()
    {
        var skills = new SkillState { FreeXp = double.NaN, Lines = [SkillLine.Pet, SkillLine.Pet, SkillLine.Open, (SkillLine)99] };
        skills.Xp[SkillType.Laser] = 1e12;
        skills.Xp[SkillType.Shield] = -5;
        skills.Xp[SkillType.Engine] = double.NaN;
        skills.Xp[(SkillType)3] = 50;
        skills.Normalize();
        Assert.Equal([SkillType.Laser], skills.Xp.Keys);
        Assert.Equal(400_000, skills.XpIn(SkillType.Laser));
        Assert.Equal(0, skills.FreeXp);
        Assert.Equal([SkillLine.Pet], skills.Lines);
    }

    [Fact]
    public void Every_player_ship_and_drone_has_its_skill()
    {
        foreach (var ship in ShipCatalog.PlayerShips) Assert.Equal(ship, SkillCatalog.ShipOf(SkillCatalog.Of(ship)));
        foreach (var drone in DroneCatalog.All) Assert.Equal(drone, SkillCatalog.DroneOf(SkillCatalog.Of(drone)));
        Assert.Null(SkillCatalog.ShipOf(SkillType.Laser));
        Assert.Null(SkillCatalog.DroneOf(SkillType.ShipStarter));
        Assert.All(ShipCatalog.PlayerShips, ship => Assert.True(ShipCatalog.Get(ship).XpReward > 0));
    }

    [Fact]
    public void Xp_can_be_taken_back_out_of_a_skill_or_all_of_them_for_testing()
    {
        var state = HangarState.CreateStarter();
        state.Skills.FreeXp = 2000;
        SkillRules.Invest(state, SkillType.Laser, 1500);
        SkillRules.Invest(state, SkillType.Shield, 250);
        Assert.Equal(HangarError.InvalidCount, SkillRules.TakeBack(state, SkillType.Laser, 0).Error);
        Assert.Equal(HangarError.UnknownItem, SkillRules.TakeBack(state, (SkillType)1, 10).Error);

        Assert.True(SkillRules.TakeBack(state, SkillType.Laser, 1000).LoadoutChanged); // level 2 to 1
        Assert.Equal(1, state.Skills.Level(SkillType.Laser));
        Assert.Equal(1250, state.Skills.FreeXp);
        Assert.False(SkillRules.TakeBack(state, SkillType.Laser, 100).LoadoutChanged);
        Assert.True(SkillRules.TakeBack(state, SkillType.Laser, 9999).Ok); // no more than there is
        Assert.Equal(1750, state.Skills.FreeXp);

        Assert.True(SkillRules.TakeBackAll(state).LoadoutChanged);
        Assert.Empty(state.Skills.Xp);
        Assert.Equal(2000, state.Skills.FreeXp);
    }

    [Fact]
    public void A_pet_that_falls_in_level_loses_the_modules_it_has_no_slot_for()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000_000);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        foreach (var module in new[] { PetModule.Defense, PetModule.Collect })
        {
            HangarRules.BuyPetModule(state, module);
            HangarRules.FitPetModule(state, module, true);
        }
        HangarRules.SetPetModule(state, PetModule.Collect);
        Assert.Equal(2, state.ActivePet!.Fitted.Count);

        SkillRules.TakeBackAll(state);
        Assert.Equal([PetModule.Defense], state.ActivePet.Fitted);
        Assert.Equal(PetModule.None, state.ActivePet.ActiveModule);
        Assert.Equal(1, state.Here().PetModules[PetModule.Collect]); // back in the inventory
    }
}
