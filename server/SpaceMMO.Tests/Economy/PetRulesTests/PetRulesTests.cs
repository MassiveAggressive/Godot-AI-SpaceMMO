using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class PetRulesTests
{
    /// <summary>A Bastion with a pet put with it.</summary>
    private static HangarState WithPet()
    {
        var state = Hangars.VeteranWithHelpers(credits: 1_000_000);
        Assert.True(HangarRules.BuyPet(state).Ok);
        Assert.True(HangarRules.SetShipPet(state, state.Pets[0].Id, true).Ok);
        return state;
    }

    [Fact]
    public void Pets_and_their_modules_are_bought_like_everything_else_as_many_as_one_likes()
    {
        var state = Hangars.VeteranWithHelpers(credits: 1_000_000);
        Assert.True(HangarRules.BuyPetModule(state, PetModule.Defense, 2).Ok); // also without a pet
        Assert.Equal(HangarError.NoPet, HangarRules.FitPetModule(state, PetModule.Defense, true).Error);
        Assert.Equal("pet:3", HangarRules.BuyPet(state, 3).Reference);
        Assert.Equal("pet", HangarRules.BuyPet(state).Reference);
        Assert.Equal(1_000_000 - 4 * PetCatalog.Price - 2 * PetCatalog.ModulePrice(PetModule.Defense), state.Credits);
        Assert.Equal(4, state.Pets.Select(pet => pet.Id).Distinct().Count());
        Assert.Null(state.ActivePet); // in the hangar until put with a ship
        Assert.Equal(HangarError.PetNotOnShip, HangarRules.FitPetModule(state, PetModule.Defense, true).Error);
        Assert.Equal(HangarError.InvalidCount, HangarRules.BuyPet(state, HangarRules.MaxItemsPerPurchase + 1).Error);
        Assert.Equal(HangarError.InvalidCount, HangarRules.BuyPet(state, -1).Error);
        state.Credits = PetCatalog.Price * 2 - 1;
        Assert.Equal(HangarError.NotEnoughCredits, HangarRules.BuyPet(state, 2).Error);
    }

    [Fact]
    public void Modules_go_from_the_inventory_into_the_ships_pet_and_back()
    {
        var state = WithPet();
        HangarRules.BuyPetModule(state, PetModule.Defense, 2);
        HangarRules.BuyPetModule(state, PetModule.Kamikaze);
        Assert.True(HangarRules.FitPetModule(state, PetModule.Defense, true).Ok);
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.FitPetModule(state, PetModule.Defense, true).Error); // each kind once
        Assert.Equal(1, state.Here().PetModules[PetModule.Defense]);
        Assert.Equal(HangarError.NotOwned, HangarRules.FitPetModule(state, PetModule.Collect, true).Error);
        Assert.Equal(HangarError.NotEquipped, HangarRules.SetPetModule(state, PetModule.Kamikaze).Error);
        Assert.True(HangarRules.SetPetModule(state, PetModule.Defense).Ok);

        // A second pet has slots of its own: the spare one goes there; put with the ship it takes the first one's place.
        HangarRules.BuyPet(state);
        Assert.True(HangarRules.SetShipPet(state, state.Pets[1].Id, true).Ok);
        Assert.True(HangarRules.FitPetModule(state, PetModule.Defense, true).Ok);
        Assert.False(state.Here().PetModules.ContainsKey(PetModule.Defense));
        Assert.Equal([PetModule.Defense], state.Pets[0].Fitted);
        Assert.Equal(PetModule.Defense, state.Pets[0].ActiveModule);

        HangarRules.SetPetModule(state, PetModule.Defense);
        Assert.True(HangarRules.FitPetModule(state, PetModule.Defense, false).Ok);
        Assert.Equal(PetModule.None, state.ActivePet!.ActiveModule);
        Assert.Equal(1, state.Here().PetModules[PetModule.Defense]);
        Assert.Equal(HangarError.NotEquipped, HangarRules.FitPetModule(state, PetModule.Defense, false).Error);
        state.Skills.Set(SkillType.PetControl, 0); // one slot
        Assert.True(HangarRules.FitPetModule(state, PetModule.Defense, true).Ok);
        state.Skills.Set(SkillType.PetControl, 5);
        Assert.True(HangarRules.FitPetModule(state, PetModule.Kamikaze, true).Ok);
    }

    [Fact]
    public void Items_go_onto_the_pet_once_free_and_count_for_it_not_the_ship()
    {
        var state = WithPet();
        var laser = state.Items[0]; // fitted to the ship
        var shipDamage = LoadoutMath.Compute(state).LaserDamageMax;

        // Used on the ship: not free for the pet until taken off.
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.EquipPet(state, laser.Id).Error);
        Assert.True(HangarRules.Unequip(state, laser.Id).LoadoutChanged);
        Assert.True(HangarRules.EquipPet(state, laser.Id).Ok);
        Assert.Equal(state.ActiveShip, laser.Fit?.Ship);
        Assert.True(laser.IsOnPet(ShipType.Bastion));
        Assert.True(LoadoutMath.Compute(state).LaserDamageMax < shipDamage);
        Assert.True(PetCatalog.Stats(state, 30f).LaserDamageMax > 0);
        HangarRules.BuyItem(state, ItemType.Laser1);
        state.Skills.Set(SkillType.PetControl, 0); // one laser slot
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.EquipPet(state, state.Items[^1].Id).Error);

        // On the pet it cannot go back on the ship, until it comes off the pet.
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id).Error);
        Assert.True(HangarRules.UnequipPet(state, laser.Id).Ok);
        Assert.True(HangarRules.Equip(state, laser.Id).Ok);
        Assert.False(laser.IsOnPet(ShipType.Bastion));
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipPet(state, laser.Id).Error);
    }

    [Fact]
    public void Another_pet_put_with_the_ship_takes_over_its_lasers_and_taking_it_off_frees_them()
    {
        var state = WithPet();
        HangarRules.BuyPet(state);
        HangarRules.BuyItem(state, ItemType.Laser1);
        var laser = state.Items[^1];
        HangarRules.EquipPet(state, laser.Id);
        state.Pets[0].Materials[MaterialType.Iron] = 5;

        Assert.True(HangarRules.SetShipPet(state, state.Pets[1].Id, true).Ok);
        Assert.True(laser.IsOnPet(ShipType.Bastion));
        Assert.Equal(0, state.PetMaterialsHeld); // what the first one holds waits in it
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.SetShipPet(state, state.Pets[1].Id, true).Error);
        Assert.Equal(HangarError.NoPet, HangarRules.SetShipPet(state, 999, true).Error);

        Assert.True(HangarRules.SetShipPet(state, 0, false).Ok);
        Assert.False(laser.IsTakenIn(ShipType.Bastion));
        Assert.Equal(HangarError.PetNotOnShip, HangarRules.SetShipPet(state, 0, false).Error);
        Assert.Equal(5, state.Pets[0].Materials[MaterialType.Iron]);
    }

    [Fact]
    public void Taking_everything_off_empties_the_pet_and_its_module_slots_too()
    {
        var state = WithPet();
        HangarRules.BuyItem(state, ItemType.Laser1);
        var laser = state.Items[^1];
        Assert.True(HangarRules.EquipPet(state, laser.Id).Ok);
        Assert.True(HangarRules.UnequipAll(state).Ok);
        Assert.False(laser.IsOnPet(ShipType.Bastion));
        Assert.DoesNotContain(state.Items, item => item.IsTakenIn(state.ActiveShip));

        // Only a module fitted: still something to take off.
        HangarRules.BuyPetModule(state, PetModule.Defense);
        HangarRules.FitPetModule(state, PetModule.Defense, true);
        HangarRules.SetPetModule(state, PetModule.Defense);
        Assert.True(HangarRules.UnequipAll(state).Ok);
        Assert.Empty(state.ActivePet!.Fitted);
        Assert.Equal(PetModule.None, state.ActivePet.ActiveModule);
        Assert.Equal(1, state.Here().PetModules[PetModule.Defense]);
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipAll(state).Error);
    }
}
