using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class PetRulesTests
{
    [Fact]
    public void A_pet_is_bought_once_and_its_modules_fill_its_slots()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        Assert.Equal(HangarError.NoPet, HangarRules.BuyPetModule(state, PetModule.Defense).Error);
        Assert.True(HangarRules.BuyPet(state).Ok);
        Assert.Equal(HangarError.AlreadyOwned, HangarRules.BuyPet(state).Error);
        Assert.Equal(1_000_000 - PetCatalog.Price, state.Credits);

        Assert.True(HangarRules.BuyPetModule(state, PetModule.Defense).Ok);
        Assert.True(HangarRules.BuyPetModule(state, PetModule.Kamikaze).Ok);
        Assert.Equal([PetModule.Defense], state.Pet!.Fitted); // one module slot at level 0
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.FitPetModule(state, PetModule.Kamikaze, true).Error);
        Assert.Equal(HangarError.NotEquipped, HangarRules.SetPetModule(state, PetModule.Kamikaze).Error);
        Assert.True(HangarRules.SetPetModule(state, PetModule.Defense).Ok);
        Assert.True(HangarRules.FitPetModule(state, PetModule.Defense, false).Ok);
        Assert.Equal(PetModule.None, state.Pet.ActiveModule);
        Assert.True(HangarRules.FitPetModule(state, PetModule.Kamikaze, true).Ok);
    }

    [Fact]
    public void Upgrades_raise_the_hull_and_open_slots()
    {
        var state = HangarState.CreateStarter(credits: 100_000_000);
        HangarRules.BuyPet(state);
        Assert.Equal((1, 1, 1), (PetCatalog.LaserSlots(0), PetCatalog.ShieldSlots(0), PetCatalog.ModuleSlots(0)));
        for (var level = 1; level <= PetCatalog.MaxLevel; level++)
        {
            Assert.True(HangarRules.UpgradePet(state).Ok);
            Assert.True(PetCatalog.MaxHull(level) > PetCatalog.MaxHull(level - 1));
        }
        Assert.Equal(HangarError.MaxLevel, HangarRules.UpgradePet(state).Error);
        Assert.Equal((4, 3, 3), (PetCatalog.LaserSlots(10), PetCatalog.ShieldSlots(10), PetCatalog.ModuleSlots(10)));
    }

    [Fact]
    public void Items_go_onto_the_pet_once_free_and_count_for_it_not_the_ship()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        HangarRules.BuyPet(state);
        var laser = state.Items[0]; // fitted to the starter ship
        var shipDamage = LoadoutMath.Compute(state).LaserDamageMax;

        // Used on the ship in this configuration: not free for the pet until taken off.
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.EquipPet(state, laser.Id, 1).Error);
        Assert.True(HangarRules.Unequip(state, laser.Id, 1).LoadoutChanged);
        Assert.True(HangarRules.EquipPet(state, laser.Id, 1).Ok);
        Assert.Empty(laser.ShipsOn(1));
        Assert.True(laser.IsOnPet(ShipType.Starter, 1));
        Assert.False(laser.IsOnPet(ShipType.Starter, 2));
        Assert.True(LoadoutMath.Compute(state).LaserDamageMax < shipDamage);
        Assert.True(PetCatalog.Stats(state, 30f).LaserDamageMax > 0);
        HangarRules.BuyItem(state, ItemType.Laser1);
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.EquipPet(state, state.Items[^1].Id, 1).Error);

        // On the pet it cannot go back on the ship in that configuration, until it comes off the pet.
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id, 1).Error);
        Assert.True(HangarRules.UnequipPet(state, laser.Id, 1).Ok);
        Assert.True(HangarRules.Equip(state, laser.Id, 1).Ok);
        Assert.False(laser.IsOnPet(ShipType.Starter, 1));
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipPet(state, laser.Id, 1).Error);
    }

    [Fact]
    public void Taking_everything_off_empties_the_pet_of_that_configuration_only()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        HangarRules.BuyPet(state);
        HangarRules.BuyItem(state, ItemType.Laser1);
        var laser = state.Items[^1];
        Assert.True(HangarRules.EquipPet(state, laser.Id, 1).Ok);
        Assert.True(HangarRules.EquipPet(state, laser.Id, 2).Ok);

        Assert.True(HangarRules.UnequipAll(state, 1).Ok);

        Assert.False(laser.IsOnPet(ShipType.Starter, 1));
        Assert.True(laser.IsOnPet(ShipType.Starter, 2));
        Assert.Empty(state.Items.Where(i => i.IsTakenIn(state.ActiveShip, 1)));
    }

    [Fact]
    public void Taking_everything_off_also_takes_the_pet_modules_out()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        HangarRules.BuyPet(state);
        Assert.True(HangarRules.BuyPetModule(state, PetModule.Defense).Ok);
        Assert.True(HangarRules.SetPetModule(state, PetModule.Defense).Ok);

        // Only a module fitted: still something to take off.
        foreach (var item in state.Items) item.TakeOff(1, state.ActiveShip);
        Assert.True(HangarRules.UnequipAll(state, 1).Ok);

        Assert.Empty(state.Pet!.Fitted);
        Assert.Equal(PetModule.None, state.Pet.ActiveModule);
        Assert.Contains(PetModule.Defense, state.Pet.Modules);
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipAll(state, 1).Error);
    }
}
