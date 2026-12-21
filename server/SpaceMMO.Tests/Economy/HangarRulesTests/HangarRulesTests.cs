using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class HangarRulesTests
{
    [Fact]
    public void Starter_kit_matches_the_old_starter_ship()
    {
        var stats = LoadoutMath.Compute(HangarState.CreateStarter());
        Assert.Equal(4000, stats.MaxHull);
        Assert.Equal(2000, stats.MaxShield);
        Assert.Equal(90, stats.LaserDamageMin);
        Assert.Equal(130, stats.LaserDamageMax);
        Assert.Equal(36f, stats.Speed);
    }

    [Fact]
    public void Buying_needs_credits_and_takes_them()
    {
        var state = HangarState.CreateStarter(credits: 1000);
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
    public void Equipping_respects_the_slots_of_each_kind()
    {
        var state = HangarState.CreateStarter(credits: 100_000);
        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.Equip(state, laser.Id, 1).Error); // 2 of 2 laser slots used

        HangarRules.BuyItem(state, ItemType.Engine1);
        var engine = state.Items[^1];
        var equipped = HangarRules.Equip(state, engine.Id, 1); // 1 of 2 generator slots used
        Assert.True(equipped.LoadoutChanged);
        Assert.Equal(38f, LoadoutMath.Compute(state).Speed);

        var oldLaser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        Assert.True(HangarRules.Unequip(state, oldLaser.Id, 1).Ok);
        Assert.True(HangarRules.Equip(state, laser.Id, 1).Ok);
        Assert.Equal(45 + 60, LoadoutMath.Compute(state).LaserDamageMin);
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id, 1).Error);
        Assert.Equal(HangarError.NotEquipped, HangarRules.Unequip(state, oldLaser.Id, 1).Error);
        Assert.Equal(HangarError.NotOwned, HangarRules.Equip(state, 999, 1).Error);
    }

    [Fact]
    public void Upgrades_cost_more_each_level_and_stop_at_the_maximum()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        var shield = state.ItemsOn(ShipType.Starter).Single(i => i.Type == ItemType.Shield1);
        long spent = 0;
        for (var level = 1; level <= HangarRules.MaxLevel; level++)
        {
            var result = HangarRules.Upgrade(state, shield.Id);
            Assert.True(result.Ok);
            Assert.Equal(500 * level, result.Spent.Credits);
            spent += result.Spent.Credits;
        }
        Assert.Equal(HangarError.MaxLevel, HangarRules.Upgrade(state, shield.Id).Error);
        Assert.Equal(1_000_000 - spent, state.Credits);
        Assert.Equal(2600, LoadoutMath.Compute(state).MaxShield); // +30%
    }

    [Fact]
    public void Ships_are_bought_once_and_share_the_item_pool()
    {
        var state = HangarState.CreateStarter(credits: 15_000);
        Assert.Equal(HangarError.NotOwned, HangarRules.ActivateShip(state, ShipType.Lancer).Error);
        Assert.True(HangarRules.BuyShip(state, ShipType.Lancer).Ok);
        Assert.Equal(5_000, state.Credits);
        Assert.Equal(HangarError.AlreadyOwned, HangarRules.BuyShip(state, ShipType.Lancer).Error);
        Assert.Equal(HangarError.UnknownShip, HangarRules.BuyShip(state, ShipType.Spartakus).Error);

        Assert.True(HangarRules.ActivateShip(state, ShipType.Lancer).LoadoutChanged);
        var bare = LoadoutMath.Compute(state);
        Assert.Equal(8000, bare.MaxHull);
        Assert.Equal(0, bare.LaserDamageMax);

        // The starter's laser fits the Lancer too and stays on the starter.
        var laser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        Assert.True(HangarRules.Equip(state, laser.Id, 1).Ok);
        Assert.Equal([ShipType.Starter, ShipType.Lancer], laser.ShipsOn(1));
        Assert.Equal(2, state.ItemsIn(ShipType.Starter, 1).Count(i => i.Type == ItemType.Laser1));
        Assert.True(LoadoutMath.Compute(state).LaserDamageMax > 0);

        // Taking it off the Lancer leaves it on the starter; taking all off empties only the active ship.
        Assert.True(HangarRules.Unequip(state, laser.Id, 1).Ok);
        Assert.Equal([ShipType.Starter], laser.ShipsOn(1));
        HangarRules.Equip(state, laser.Id, 1);
        HangarRules.Equip(state, state.Items[2].Id, 1);
        Assert.True(HangarRules.UnequipAll(state, 1).LoadoutChanged);
        Assert.Empty(state.ItemsIn(ShipType.Lancer, 1));
        Assert.Equal(3, state.ItemsIn(ShipType.Starter, 1).Count());
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipAll(state, 1).Error);
    }

    [Fact]
    public void Ammunition_is_used_per_laser_and_falls_back_to_another_in_stock()
    {
        var state = HangarState.CreateStarter(credits: 100);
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
        var state = HangarState.CreateStarter(credits: 100);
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
    public void Older_hangars_get_the_starter_ammunition_once()
    {
        var state = new HangarState { Ships = [ShipType.Starter] };
        state.Ammo[AmmoType.Standard] = 5;
        state.Normalize();
        Assert.Equal(HangarState.StarterAmmo + 5, state.AmmoCount(AmmoType.Standard));
        state.Normalize();
        Assert.Equal(HangarState.StarterAmmo + 5, state.AmmoCount(AmmoType.Standard));
        var fresh = HangarState.CreateStarter();
        fresh.Normalize();
        Assert.Equal(HangarState.StarterAmmo, fresh.AmmoCount(AmmoType.Standard));
    }

    [Fact]
    public void Each_configuration_has_its_own_items_and_slots()
    {
        var state = HangarState.CreateStarter(credits: 100_000);
        var laser = state.Items[0];
        var shield = state.ItemsOn(ShipType.Starter).Single(i => i.Type == ItemType.Shield1);
        Assert.Empty(state.ItemsIn(ShipType.Starter, 2)); // a new pilot's kit is in configuration 1

        // The same laser in both configurations.
        var both = HangarRules.Equip(state, laser.Id, 2);
        Assert.True(both.Ok);
        Assert.False(both.LoadoutChanged); // configuration 1 is in use
        Assert.True(laser.IsIn(ShipType.Starter, 1) && laser.IsIn(ShipType.Starter, 2));
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id, 2).Error);

        // An engine only in configuration 2: no shield there, more speed.
        HangarRules.BuyItem(state, ItemType.Engine1);
        var engine = state.Items[^1];
        Assert.True(HangarRules.Equip(state, engine.Id, 2).Ok);
        var first = LoadoutMath.Compute(state);
        Assert.True(HangarRules.SwitchConfig(state, 2).LoadoutChanged);
        var second = LoadoutMath.Compute(state);
        Assert.True(second.Speed > first.Speed);
        Assert.True(second.MaxShield < first.MaxShield);
        Assert.Equal(1, LoadoutMath.LaserCount(state));

        // Out of configuration 2 the laser stays in 1; out of both it is in storage.
        Assert.True(HangarRules.Unequip(state, laser.Id, 2).Ok);
        Assert.True(laser.IsIn(ShipType.Starter, 1));
        Assert.True(HangarRules.Unequip(state, laser.Id, 1).Ok);
        Assert.True(laser.IsStored);
        Assert.Equal(HangarError.NotEquipped, HangarRules.Unequip(state, shield.Id, 2).Error);

        Assert.Equal(HangarError.InvalidCount, HangarRules.SwitchConfig(state, 3).Error);
        Assert.Equal(HangarError.InvalidCount, HangarRules.Equip(state, laser.Id, 0).Error);
    }

    [Fact]
    public void Drones_carry_lasers_and_shields_and_count_for_the_ship()
    {
        var state = HangarState.CreateStarter(credits: 200_000);
        var before = LoadoutMath.Compute(state);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Spark).LoadoutChanged);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Sentinel).Ok);
        Assert.Equal(200_000 - 20_000 - 75_000, state.Credits);
        var spark = state.Drones[0];
        var sentinel = state.Drones[1];
        Assert.NotEqual(spark.Id, sentinel.Id);

        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        HangarRules.BuyItem(state, ItemType.Shield2);
        var shield = state.Items[^1];
        HangarRules.BuyItem(state, ItemType.Engine1);
        var engine = state.Items[^1];

        Assert.Equal(HangarError.NotForDrone, HangarRules.EquipDrone(state, engine.Id, spark.Id, 1).Error);
        Assert.True(HangarRules.EquipDrone(state, laser.Id, spark.Id, 1).LoadoutChanged);
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.EquipDrone(state, shield.Id, spark.Id, 1).Error); // 1 slot
        Assert.True(HangarRules.EquipDrone(state, shield.Id, sentinel.Id, 1).Ok);
        Assert.Equal(HangarError.NotOwned, HangarRules.EquipDrone(state, shield.Id, 999, 1).Error);

        var after = LoadoutMath.Compute(state);
        Assert.Equal(before.LaserDamageMax + 85, after.LaserDamageMax);
        Assert.Equal(before.MaxShield + 3000, after.MaxShield);
        Assert.Equal(3, LoadoutMath.LaserCount(state)); // two on the ship, one on a drone

        // Configuration 2 is its own layout: the laser goes on the ship there and stays on the drone in 1.
        Assert.True(HangarRules.Equip(state, state.Items[0].Id, 2).Ok);
        Assert.True(HangarRules.EquipDrone(state, laser.Id, sentinel.Id, 2).Ok);
        Assert.True(laser.IsOnDrone(spark.Id, ShipType.Starter, 1) && laser.IsOnDrone(sentinel.Id, ShipType.Starter, 2));
        // An item is used once per configuration: on a drone it cannot also go on the ship (or the pet) there.
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id, 1).Error);
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.EquipDrone(state, state.Items[0].Id, sentinel.Id, 2).Error);
        Assert.True(HangarRules.Unequip(state, laser.Id, 1).Ok);
        Assert.Empty(state.ItemsOnDrone(spark.Id, ShipType.Starter, 1));

        for (var i = state.Drones.Count; i < HangarRules.MaxDrones; i++) state.Drones.Add(new OwnedDrone { Id = 1000 + i });
        Assert.Equal(HangarError.TooManyDrones, HangarRules.BuyDrone(state, DroneType.Spark).Error);
    }

    [Fact]
    public void Sold_drones_pay_back_half_and_leave_their_items_in_the_inventory()
    {
        var state = HangarState.CreateStarter(credits: 100_000);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        var drone = state.Drones[0];
        var shield = state.ItemsOn(ShipType.Starter).Single(i => i.Type == ItemType.Shield1);
        HangarRules.EquipDrone(state, shield.Id, drone.Id, 2);

        var sold = HangarRules.SellDrone(state, drone.Id);
        Assert.True(sold.LoadoutChanged);
        Assert.Equal(-37_500, sold.Spent.Credits);
        Assert.Equal(100_000 - 75_000 + 37_500, state.Credits);
        Assert.Empty(state.Drones);
        Assert.Null(shield.DroneIn(ShipType.Starter, 2));
        Assert.True(shield.IsIn(ShipType.Starter, 1)); // configuration 1 untouched
        Assert.Equal(HangarError.NotOwned, HangarRules.SellDrone(state, drone.Id).Error);
    }

    [Fact]
    public void Unequip_all_empties_the_ship_and_the_drones_and_the_saved_layout_comes_back()
    {
        var state = HangarState.CreateStarter(credits: 100_000);
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.BuyItem(state, ItemType.Laser1);
        var droneLaser = state.Items[^1];
        HangarRules.EquipDrone(state, droneLaser.Id, state.Drones[0].Id, 1);
        Assert.Equal(HangarError.NothingSaved, HangarRules.RestoreLayout(state).Error);
        Assert.True(HangarRules.SaveLayout(state).Ok);

        Assert.True(HangarRules.UnequipAll(state, 1).LoadoutChanged);
        Assert.Empty(state.ActiveItems);
        Assert.Equal(HangarError.NotEquipped, HangarRules.UnequipAll(state, 1).Error);

        HangarRules.BuyItem(state, ItemType.Shield1);
        var bought = state.Items[^1];
        HangarRules.Equip(state, bought.Id, 1);
        Assert.True(HangarRules.RestoreLayout(state).LoadoutChanged);
        Assert.Equal(4, state.ActiveItems.Count());
        Assert.Equal(state.Drones[0].Id, droneLaser.DroneIn(ShipType.Starter, 1));
        Assert.True(bought.IsStored); // bought after the save

        // A drone sold since the save leaves its place empty.
        HangarRules.SellDrone(state, state.Drones[0].Id);
        HangarRules.RestoreLayout(state);
        Assert.True(droneLaser.IsStored);
    }

    [Fact]
    public void Every_ship_has_its_own_layout_drones_and_pet_included_and_can_be_edited_without_flying_it()
    {
        var state = HangarState.CreateStarter(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.BuyPet(state);
        for (var i = 0; i < 3; i++) HangarRules.BuyItem(state, ItemType.Laser1);
        var drone = state.Drones[0].Id;
        var (a, b, c) = (state.Items[^3], state.Items[^2], state.Items[^1]);

        // The starter (flown): one laser on its drone, one on its pet.
        Assert.True(HangarRules.EquipDrone(state, a.Id, drone, 1).LoadoutChanged);
        Assert.True(HangarRules.EquipPet(state, b.Id, 1).Ok);

        // The Lancer, edited without flying it: its drone and pet start empty, the same items are free for it.
        Assert.Empty(state.ItemsOnDrone(drone, ShipType.Lancer, 1));
        Assert.Empty(state.ItemsOnPet(ShipType.Lancer, 1));
        var lancerDrone = HangarRules.EquipDrone(state, b.Id, drone, 1, ShipType.Lancer);
        Assert.True(lancerDrone.Ok);
        Assert.False(lancerDrone.LoadoutChanged); // not the ship flown
        Assert.True(HangarRules.EquipPet(state, a.Id, 1, ShipType.Lancer).Ok);
        Assert.True(HangarRules.Equip(state, c.Id, 1, ShipType.Lancer).Ok);
        Assert.Equal(ShipType.Starter, state.ActiveShip);

        // The starter's layout is untouched.
        Assert.True(a.IsOnDrone(drone, ShipType.Starter, 1) && b.IsOnPet(ShipType.Starter, 1));
        Assert.True(b.IsOnDrone(drone, ShipType.Lancer, 1) && a.IsOnPet(ShipType.Lancer, 1) && c.IsIn(ShipType.Lancer, 1));
        Assert.DoesNotContain(c, state.ActiveItems);

        // Flying the Lancer brings its own drone and pet layout.
        HangarRules.ActivateShip(state, ShipType.Lancer);
        Assert.Contains(b, state.ActiveItems);
        Assert.Contains(c, state.ActiveItems);
        Assert.DoesNotContain(a, state.ActiveItems); // on the pet
        Assert.Equal([a], state.ItemsOnPet(state.ActiveShip, 1));

        // Taking everything off the starter leaves the Lancer alone.
        Assert.True(HangarRules.UnequipAll(state, 1, ShipType.Starter).Ok);
        Assert.False(a.IsTakenIn(ShipType.Starter, 1));
        Assert.True(a.IsOnPet(ShipType.Lancer, 1));

        // A sold drone leaves every ship.
        HangarRules.SellDrone(state, drone);
        Assert.False(b.IsTakenIn(ShipType.Lancer, 1));
    }
}
