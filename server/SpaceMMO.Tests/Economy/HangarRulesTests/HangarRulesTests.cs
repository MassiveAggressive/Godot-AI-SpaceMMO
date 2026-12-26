using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class HangarRulesTests
{
    [Fact]
    public void Starter_kit_is_the_starter_ship_with_three_lasers()
    {
        var stats = LoadoutMath.Compute(HangarState.CreateStarter());
        Assert.Equal(4000, stats.MaxHull);
        Assert.Equal(3000, stats.MaxShield);
        Assert.Equal(135, stats.LaserDamageMin);
        Assert.Equal(195, stats.LaserDamageMax);
        Assert.Equal(38f, stats.Speed);
    }

    [Fact]
    public void Buying_needs_credits_and_takes_them()
    {
        var state = Hangars.Veteran(credits: 1000);
        Assert.Equal(HangarError.NotEnoughCredits, HangarRules.BuyItem(state, ItemType.Laser1).Error);
        Assert.Equal(1000, state.Credits);

        state.Credits = 2500;
        var result = HangarRules.BuyItem(state, ItemType.Laser1);
        Assert.True(result.Ok);
        Assert.Equal(2000, result.Spent.Credits);
        Assert.Equal(500, state.Credits);
        Assert.True(state.Items[^1].IsStored); // bought into storage
        Assert.Equal(HangarError.UnknownItem, HangarRules.BuyItem(state, (ItemType)99).Error);
    }

    [Fact]
    public void Equipping_respects_the_weapon_slots()
    {
        var state = Hangars.Veteran(credits: 100_000);
        HangarRules.BuyItem(state, ItemType.RocketLauncher1);
        var launcher = state.Items[^1];
        Assert.True(HangarRules.Equip(state, launcher.Id).LoadoutChanged); // a weapon slot, like a laser
        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.Equip(state, laser.Id).Error); // 3 of 3 used

        var oldLaser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        Assert.True(HangarRules.Unequip(state, oldLaser.Id).Ok);
        Assert.True(HangarRules.Equip(state, laser.Id).Ok);
        Assert.Equal((45 + 60) * state.Bonus(BonusKind.LaserDamage), LoadoutMath.Compute(state).LaserDamageMin, 0.51);
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id).Error);
        Assert.Equal(HangarError.NotEquipped, HangarRules.Unequip(state, oldLaser.Id).Error);
        Assert.Equal(HangarError.NotOwned, HangarRules.Equip(state, 999).Error);
    }

    [Fact]
    public void Ships_are_bought_and_a_thing_is_on_one_ship_only()
    {
        var state = Hangars.Veteran(credits: 15_000);
        Assert.Equal(HangarError.NotOwned, HangarRules.ActivateShip(state, ShipType.Lancer).Error);
        Assert.True(HangarRules.BuyShip(state, ShipType.Lancer).Ok);
        Assert.Equal(5_000, state.Credits);
        Assert.Equal(HangarError.NotEnoughCredits, HangarRules.BuyShip(state, ShipType.Lancer).Error); // one more of the same is fine, but for the price
        Assert.Equal(HangarError.UnknownShip, HangarRules.BuyShip(state, ShipType.Spartakus).Error);

        Assert.True(HangarRules.ActivateShip(state, ShipType.Lancer).LoadoutChanged);
        var bare = LoadoutMath.Compute(state);
        Assert.Equal(8000 * state.Bonus(BonusKind.Hull), bare.MaxHull, 0.51);
        Assert.Equal(6000 * state.Bonus(BonusKind.Shield), bare.MaxShield, 0.51); // the ship's own, nothing fitted
        Assert.Equal(43f * state.Bonus(BonusKind.Speed), bare.Speed, 0.01f);
        Assert.Equal(0, bare.LaserDamageMax);

        // The starter's laser fits the Lancer only once it is off the starter.
        var laser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        Assert.Equal(HangarError.OnOtherShip, HangarRules.Equip(state, laser.Id).Error);
        Assert.True(HangarRules.Unequip(state, laser.Id, ShipType.Starter).Ok);
        Assert.True(HangarRules.Equip(state, laser.Id).Ok);
        Assert.Equal((ShipId)ShipType.Lancer, laser.Fit?.Ship);
        Assert.Single(state.ItemsOn(ShipType.Starter));
        Assert.True(LoadoutMath.Compute(state).LaserDamageMax > 0);

        // Off the ship it is in the station's inventory; taking all off empties only the active ship.
        Assert.True(HangarRules.Unequip(state, laser.Id).Ok);
        Assert.Null(laser.Fit);
        Assert.Equal(Place.AtStation(state.Station), laser.At);
        HangarRules.Equip(state, laser.Id);
        Assert.True(HangarRules.UnequipAll(state).LoadoutChanged);
        Assert.Empty(state.ItemsOn(ShipType.Lancer));
        Assert.Single(state.ItemsOn(ShipType.Starter));
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipAll(state).Error);
    }

    [Fact]
    public void Ammunition_is_used_per_laser_and_falls_back_to_another_in_stock()
    {
        var state = Hangars.Veteran(credits: 100);
        Assert.Equal(HangarState.StarterAmmo, state.AmmoCount(AmmoType.Standard));
        Assert.Equal(HangarError.InvalidCount, HangarRules.BuyAmmo(state, AmmoType.Dense, 0).Error);
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Dense, 5).Ok);
        Assert.Equal(90, state.Credits);
        HangarRules.SelectAmmo(state, AmmoType.Dense);

        var lasers = LoadoutMath.LaserCount(state);
        Assert.Equal(2, lasers);
        Assert.Equal(2f, HangarRules.ConsumeAmmo(state, lasers));
        Assert.Equal(2f, HangarRules.ConsumeAmmo(state, lasers));
        Assert.Equal(1, state.AmmoCount(AmmoType.Dense));
        Assert.Equal(1f, HangarRules.ConsumeAmmo(state, lasers)); // one round left, two needed
        Assert.Equal(AmmoType.Standard, state.SelectedAmmo);
        Assert.Equal(HangarState.StarterAmmo - 2, state.AmmoCount(AmmoType.Standard));
    }

    [Fact]
    public void No_ammunition_is_free_and_without_any_there_is_no_shot()
    {
        var state = Hangars.Veteran(credits: 100);
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Standard, 10).Ok);
        Assert.Equal(90, state.Credits);
        Assert.All(AmmoCatalog.All, type => Assert.True(AmmoCatalog.Get(type).PricePerRound > 0));

        state.Ammo.Clear();
        state.Ammo[AmmoType.Plasma] = 2;
        Assert.Equal(3f, HangarRules.ConsumeAmmo(state, 2)); // standard ran out: takes plasma
        Assert.Equal(AmmoType.Plasma, state.SelectedAmmo);
        Assert.Equal(0f, HangarRules.ConsumeAmmo(state, 2));
    }

    [Fact]
    public void Drones_carry_lasers_and_count_for_the_ship()
    {
        var state = Hangars.VeteranWithHelpers(credits: 200_000).Without(SkillType.ShipBastion);
        var before = LoadoutMath.Compute(state);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Spark).Ok);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Sentinel).Ok);
        HangarRules.SetShipDrone(state, 0, true);
        Assert.Equal(200_000 - 20_000 - 75_000, state.Credits);
        var spark = state.Drones[0];
        var sentinel = state.Drones[1];
        Assert.NotEqual(spark.Id, sentinel.Id);

        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        HangarRules.BuyItem(state, ItemType.Laser1);
        var second = state.Items[^1];
        HangarRules.BuyItem(state, ItemType.RocketLauncher1);
        var launcher = state.Items[^1];

        Assert.Equal(HangarError.NotForDrone, HangarRules.EquipDrone(state, launcher.Id, spark.Id).Error);
        Assert.True(HangarRules.EquipDrone(state, laser.Id, spark.Id).LoadoutChanged);
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.EquipDrone(state, second.Id, spark.Id).Error); // 1 slot
        Assert.True(HangarRules.EquipDrone(state, second.Id, sentinel.Id).Ok);
        Assert.Equal(HangarError.NotOwned, HangarRules.EquipDrone(state, second.Id, 999).Error);

        var after = LoadoutMath.Compute(state);
        Assert.Equal(before.LaserDamageMax + (85 + 65) * 1.1 * 1.1, after.LaserDamageMax, 1.01); // the lasers' and the drones' skills
        Assert.Equal(before.MaxShield, after.MaxShield);
        Assert.Equal(4, LoadoutMath.LaserCount(state)); // two on the ship, two on drones

        // An item is used once per ship: on a drone it cannot also go on the ship (or the pet); it may move to another drone.
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id).Error);
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.EquipDrone(state, state.Items[0].Id, sentinel.Id).Error);
        Assert.True(HangarRules.EquipDrone(state, laser.Id, sentinel.Id).Ok);
        Assert.True(laser.IsOnDrone(sentinel.Id, ShipType.Bastion) && !laser.IsOnDrone(spark.Id, ShipType.Bastion));
        Assert.True(HangarRules.Unequip(state, laser.Id).Ok);
        Assert.Empty(state.ItemsOnDrone(spark.Id, ShipType.Bastion));
        Assert.True(laser.IsStored);

        state.Credits = 10_000_000; // as many as one likes
        for (var i = 0; i < 3; i++) Assert.True(HangarRules.BuyDrone(state, DroneType.Spark, HangarRules.MaxItemsPerPurchase).Ok);
        Assert.Equal(302, state.Drones.Count);
    }

    [Fact]
    public void Sold_drones_pay_back_half_and_leave_their_items_in_the_inventory()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.SetShipDrone(state, 0, true);
        var drone = state.Drones[0];
        var laser = state.ItemsOn(ShipType.Bastion).First(i => i.Type == ItemType.Laser1);
        HangarRules.Unequip(state, laser.Id);
        HangarRules.EquipDrone(state, laser.Id, drone.Id);

        var sold = HangarRules.SellDrone(state, drone.Id);
        Assert.True(sold.LoadoutChanged);
        Assert.Equal(-37_500, sold.Spent.Credits);
        Assert.Equal(100_000 - 75_000 + 37_500, state.Credits);
        Assert.Empty(state.Drones);
        Assert.Null(laser.DroneIn(ShipType.Bastion));
        Assert.True(laser.IsStored);
        Assert.Equal(HangarError.NotOwned, HangarRules.SellDrone(state, drone.Id).Error);
    }

    [Fact]
    public void Unequip_all_empties_the_ship_and_the_drones_and_the_saved_layout_comes_back()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000);
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyItem(state, ItemType.Laser1);
        var droneLaser = state.Items[^1];
        HangarRules.EquipDrone(state, droneLaser.Id, state.Drones[0].Id);
        Assert.Equal(HangarError.NothingSaved, HangarRules.RestoreLayout(state).Error);
        Assert.True(HangarRules.SaveLayout(state).Ok);

        Assert.True(HangarRules.UnequipAll(state).LoadoutChanged);
        Assert.Empty(state.ActiveItems);
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipAll(state).Error);

        HangarRules.BuyItem(state, ItemType.Laser2);
        var bought = state.Items[^1];
        HangarRules.Equip(state, bought.Id);
        Assert.True(HangarRules.RestoreLayout(state).LoadoutChanged);
        Assert.Equal(3, state.ActiveItems.Count());
        Assert.Equal(state.Drones[0].Id, droneLaser.DroneIn(ShipType.Bastion));
        Assert.True(bought.IsStored); // bought after the save

        // A drone sold since the save leaves its place empty.
        HangarRules.SellDrone(state, state.Drones[0].Id);
        HangarRules.RestoreLayout(state);
        Assert.True(droneLaser.IsStored);
    }

    [Fact]
    public void Every_ship_has_its_own_layout_drones_and_pet_included_and_can_be_edited_without_flying_it()
    {
        var state = Hangars.VeteranWithHelpers(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Falcon);
        HangarRules.BuyDrone(state, DroneType.Sentinel, 2);
        HangarRules.BuyPet(state, 2);
        var (drone, falconDrone) = (state.Drones[0].Id, state.Drones[1].Id);
        HangarRules.SetShipDrone(state, drone, true);
        HangarRules.SetShipPet(state, state.Pets[0].Id, true);
        HangarRules.SetShipDrone(state, falconDrone, true, ShipType.Falcon);
        HangarRules.SetShipPet(state, state.Pets[1].Id, true, ShipType.Falcon);
        for (var i = 0; i < 5; i++) HangarRules.BuyItem(state, ItemType.Laser1);
        var (a, b, c, d, e) = (state.Items[^5], state.Items[^4], state.Items[^3], state.Items[^2], state.Items[^1]);

        // The Bastion (flown): one laser on its drone, one on its pet.
        Assert.True(HangarRules.EquipDrone(state, a.Id, drone).LoadoutChanged);
        Assert.True(HangarRules.EquipPet(state, b.Id).Ok);

        // The Falcon, edited without flying it, takes others: what is on the Bastion stays there.
        Assert.Empty(state.ItemsOnPet(ShipType.Falcon));
        Assert.Equal(HangarError.OnOtherShip, HangarRules.EquipDrone(state, b.Id, falconDrone, ShipType.Falcon).Error);
        var edited = HangarRules.EquipDrone(state, c.Id, falconDrone, ShipType.Falcon);
        Assert.True(edited.Ok);
        Assert.False(edited.LoadoutChanged); // not the ship flown
        Assert.True(HangarRules.EquipPet(state, d.Id, ShipType.Falcon).Ok);
        Assert.True(HangarRules.Equip(state, e.Id, ShipType.Falcon).Ok);
        Assert.Equal(ShipType.Bastion, state.ActiveShip);
        Assert.True(a.IsOnDrone(drone, ShipType.Bastion) && b.IsOnPet(ShipType.Bastion));
        Assert.DoesNotContain(e, state.ActiveItems);

        // Flying the Falcon brings its own drone and pet.
        HangarRules.ActivateShip(state, ShipType.Falcon);
        Assert.Contains(c, state.ActiveItems);
        Assert.Contains(e, state.ActiveItems);
        Assert.Equal([d], state.ItemsOnPet(state.ActiveShip));

        // Taking everything off the Bastion leaves the Falcon alone.
        Assert.True(HangarRules.UnequipAll(state, ShipType.Bastion).Ok);
        Assert.Equal(Hangars.Home, a.At);
        Assert.True(d.IsOnPet(ShipType.Falcon));

        // A sold drone leaves its ship, and what it carried stays at the station.
        HangarRules.SellDrone(state, falconDrone);
        Assert.Equal(Hangars.Home, c.At);
        Assert.Empty(state.DronesOf(ShipType.Falcon));
    }
}
