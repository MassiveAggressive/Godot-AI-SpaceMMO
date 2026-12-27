using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests.Economy;

public class FittingTrialTests
{
    private static SkillState Master()
    {
        var skills = new SkillState { AllLinesOpen = true };
        foreach (var skill in SkillCatalog.All) skills.Xp[skill] = SkillCatalog.XpFor(skill, SkillCatalog.MaxLevel);
        return skills;
    }

    private static int Spare(FittingTrial trial, ItemType type) => trial.State.Items.Single(item => item.Type == type && item.IsStored).Id;

    [Fact]
    public void Trying_things_out_changes_nothing_of_the_pilots()
    {
        var state = HangarState.CreateStarter(credits: 0);
        var items = state.Items.Count;
        var trial = FittingTrial.Of(state, state.ActiveShip);

        Assert.Equal(HangarState.StarterLasers, trial.State.ItemsOn(trial.Ship).Count());
        Assert.True(trial.Clear().Ok);
        Assert.True(trial.PutOn([Spare(trial, ItemType.Laser1)]).Ok);

        Assert.Single(trial.State.ItemsOn(trial.Ship));
        Assert.Equal(items, state.Items.Count);
        Assert.Equal(HangarState.StarterLasers, state.ItemsOn(state.ActiveShip).Count());
    }

    [Fact]
    public void There_is_always_one_of_everything_to_put_on_until_the_slots_are_full()
    {
        var trial = new FittingTrial(Master(), new SavedFitting { Ship = ShipType.Bastion });
        var slots = ShipCatalog.Get(ShipType.Bastion).WeaponSlots;
        for (var i = 0; i < slots; i++) Assert.True(trial.PutOn([Spare(trial, ItemType.Laser2)], LoadoutRules.ShipItself).Ok);
        Assert.False(trial.PutOn([Spare(trial, ItemType.Laser2)], LoadoutRules.ShipItself).Ok);

        var drone = trial.State.Drones.First(drone => drone.Type == DroneType.Guardian);
        var pet = trial.State.Pets.Single();
        Assert.True(trial.PutOn([drone.Id, pet.Id]).Ok);
        Assert.True(trial.PutOn([Spare(trial, ItemType.Laser2)], drone.Id).Ok);
        Assert.True(trial.PutOn([LoadoutRules.ModuleKey(PetModule.Defense)]).Ok);

        var fitting = trial.ToFitting();
        Assert.Equal(slots, fitting.Weapons.Count);
        Assert.Equal([ItemType.Laser2], Assert.Single(fitting.Drones).Lasers);
        Assert.Equal([PetModule.Defense], fitting.Modules);
        Assert.True(SavedFittingRules.Fits(fitting));
        Assert.Equal(ItemCatalog.All.Count, trial.State.Items.Count(item => item.IsStored));
        Assert.True(trial.RemoveDrones().Ok);
        Assert.Equal(DroneCatalog.All.Count, trial.State.Drones.Count);
        Assert.Equal(ItemCatalog.All.Count, trial.State.Items.Count(item => item.IsStored));
    }

    [Fact]
    public void A_kept_fitting_is_tried_whole_even_without_its_skills()
    {
        var fitting = new SavedFitting
        {
            Ship = ShipType.Bastion, Weapons = [ItemType.Laser5, ItemType.Laser1],
            Drones = [new FittedDrone { Type = DroneType.Sentinel, Lasers = [ItemType.Laser1] }], Pet = true, PetLasers = [ItemType.Laser1],
            Modules = [PetModule.Collect],
        };
        var trial = new FittingTrial(new SkillState(), fitting);

        Assert.Equal(SavedFittingRules.PartsOf(fitting), SavedFittingRules.PartsOf(trial.ToFitting()));
        Assert.DoesNotContain(trial.State.WorkingItems(trial.Ship), item => item.Type == ItemType.Laser5);
    }

    [Fact]
    public void On_another_ship_what_has_no_slot_is_left_out()
    {
        var trial = new FittingTrial(Master(), new SavedFitting
        {
            Ship = ShipType.Admiral, Weapons = Enumerable.Repeat(ItemType.Laser1, 13).ToList(), Drones = [new FittedDrone { Type = DroneType.Spark }], Pet = true,
        }).On(ShipType.Lancer);

        Assert.Equal(ShipType.Lancer, trial.Model);
        Assert.Equal(ShipCatalog.Get(ShipType.Lancer).WeaponSlots, trial.State.ItemsOn(trial.Ship).Count());
        Assert.Empty(trial.State.DronesOf(trial.Ship));
        Assert.Null(trial.State.PetOf(trial.Ship));
    }
}
