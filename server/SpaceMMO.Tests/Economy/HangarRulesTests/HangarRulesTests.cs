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
    public void Ships_are_bought_once_and_share_the_item_pool()
    {
        var state = Hangars.Veteran(credits: 15_000);
        Assert.Equal(HangarError.NotOwned, HangarRules.ActivateShip(state, ShipType.Lancer).Error);
        Assert.True(HangarRules.BuyShip(state, ShipType.Lancer).Ok);
        Assert.Equal(5_000, state.Credits);
        Assert.Equal(HangarError.AlreadyOwned, HangarRules.BuyShip(state, ShipType.Lancer).Error);
        Assert.Equal(HangarError.UnknownShip, HangarRules.BuyShip(state, ShipType.Spartakus).Error);

        Assert.True(HangarRules.ActivateShip(state, ShipType.Lancer).LoadoutChanged);
        var bare = LoadoutMath.Compute(state);
        Assert.Equal(8000 * state.Bonus(BonusKind.Hull), bare.MaxHull, 0.51);
        Assert.Equal(6000 * state.Bonus(BonusKind.Shield), bare.MaxShield, 0.51); // the ship's own, nothing fitted
        Assert.Equal(43f * state.Bonus(BonusKind.Speed), bare.Speed, 0.01f);
        Assert.Equal(0, bare.LaserDamageMax);

        // The starter's laser fits the Lancer too and stays on the starter.
        var laser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        Assert.True(HangarRules.Equip(state, laser.Id).Ok);
        Assert.Equal([ShipType.Starter, ShipType.Lancer], laser.ShipsOn());
        Assert.Equal(2, state.ItemsOn(ShipType.Starter).Count(i => i.Type == ItemType.Laser1));
        Assert.True(LoadoutMath.Compute(state).LaserDamageMax > 0);

        // Taking it off the Lancer leaves it on the starter; taking all off empties only the active ship.
        Assert.True(HangarRules.Unequip(state, laser.Id).Ok);
        Assert.Equal([ShipType.Starter], laser.ShipsOn());
        HangarRules.Equip(state, laser.Id);
        HangarRules.Equip(state, state.Items[1].Id);
        Assert.True(HangarRules.UnequipAll(state).LoadoutChanged);
        Assert.Empty(state.ItemsOn(ShipType.Lancer));
        Assert.Equal(2, state.ItemsOn(ShipType.Starter).Count());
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
        var state = Hangars.Veteran(credits: 200_000).Without(SkillType.ShipStarter);
        var before = LoadoutMath.Compute(state);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Spark).LoadoutChanged);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Sentinel).Ok);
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
        Assert.True(laser.IsOnDrone(sentinel.Id, ShipType.Starter) && !laser.IsOnDrone(spark.Id, ShipType.Starter));
        Assert.True(HangarRules.Unequip(state, laser.Id).Ok);
        Assert.Empty(state.ItemsOnDrone(spark.Id, ShipType.Starter));
        Assert.True(laser.IsStored);

        for (var i = state.Drones.Count; i < HangarRules.MaxDrones; i++) state.Drones.Add(new OwnedDrone { Id = 1000 + i });
        Assert.Equal(HangarError.TooManyDrones, HangarRules.BuyDrone(state, DroneType.Spark).Error);
    }

    [Fact]
    public void Sold_drones_pay_back_half_and_leave_their_items_in_the_inventory()
    {
        var state = Hangars.Veteran(credits: 100_000);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        var drone = state.Drones[0];
        var laser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        HangarRules.Unequip(state, laser.Id);
        HangarRules.EquipDrone(state, laser.Id, drone.Id);

        var sold = HangarRules.SellDrone(state, drone.Id);
        Assert.True(sold.LoadoutChanged);
        Assert.Equal(-37_500, sold.Spent.Credits);
        Assert.Equal(100_000 - 75_000 + 37_500, state.Credits);
        Assert.Empty(state.Drones);
        Assert.Null(laser.DroneIn(ShipType.Starter));
        Assert.True(laser.IsStored);
        Assert.Equal(HangarError.NotOwned, HangarRules.SellDrone(state, drone.Id).Error);
    }

    [Fact]
    public void Unequip_all_empties_the_ship_and_the_drones_and_the_saved_layout_comes_back()
    {
        var state = Hangars.Veteran(credits: 100_000);
        HangarRules.BuyDrone(state, DroneType.Spark);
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
        Assert.Equal(state.Drones[0].Id, droneLaser.DroneIn(ShipType.Starter));
        Assert.True(bought.IsStored); // bought after the save

        // A drone sold since the save leaves its place empty.
        HangarRules.SellDrone(state, state.Drones[0].Id);
        HangarRules.RestoreLayout(state);
        Assert.True(droneLaser.IsStored);
    }

    [Fact]
    public void Every_ship_has_its_own_layout_drones_and_pet_included_and_can_be_edited_without_flying_it()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.BuyPet(state);
        for (var i = 0; i < 3; i++) HangarRules.BuyItem(state, ItemType.Laser1);
        var drone = state.Drones[0].Id;
        var (a, b, c) = (state.Items[^3], state.Items[^2], state.Items[^1]);

        // The starter (flown): one laser on its drone, one on its pet.
        Assert.True(HangarRules.EquipDrone(state, a.Id, drone).LoadoutChanged);
        Assert.True(HangarRules.EquipPet(state, b.Id).Ok);

        // The Lancer, edited without flying it: its drone and pet start empty, the same items are free for it.
        Assert.Empty(state.ItemsOnDrone(drone, ShipType.Lancer));
        Assert.Empty(state.ItemsOnPet(ShipType.Lancer));
        var lancerDrone = HangarRules.EquipDrone(state, b.Id, drone, ShipType.Lancer);
        Assert.True(lancerDrone.Ok);
        Assert.False(lancerDrone.LoadoutChanged); // not the ship flown
        Assert.True(HangarRules.EquipPet(state, a.Id, ShipType.Lancer).Ok);
        Assert.True(HangarRules.Equip(state, c.Id, ShipType.Lancer).Ok);
        Assert.Equal(ShipType.Starter, state.ActiveShip);

        // The starter's layout is untouched.
        Assert.True(a.IsOnDrone(drone, ShipType.Starter) && b.IsOnPet(ShipType.Starter));
        Assert.True(b.IsOnDrone(drone, ShipType.Lancer) && a.IsOnPet(ShipType.Lancer) && c.IsIn(ShipType.Lancer));
        Assert.DoesNotContain(c, state.ActiveItems);

        // Flying the Lancer brings its own drone and pet layout.
        HangarRules.ActivateShip(state, ShipType.Lancer);
        Assert.Contains(b, state.ActiveItems);
        Assert.Contains(c, state.ActiveItems);
        Assert.DoesNotContain(a, state.ActiveItems); // on the pet
        Assert.Equal([a], state.ItemsOnPet(state.ActiveShip));

        // Taking everything off the starter leaves the Lancer alone.
        Assert.True(HangarRules.UnequipAll(state, ShipType.Starter).Ok);
        Assert.False(a.IsTakenIn(ShipType.Starter));
        Assert.True(a.IsOnPet(ShipType.Lancer));

        // A sold drone leaves every ship.
        HangarRules.SellDrone(state, drone);
        Assert.False(b.IsTakenIn(ShipType.Lancer));
    }

    [Fact]
    public void Being_destroyed_costs_every_ship_and_item_and_leaves_a_new_starter_ship()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.BuyPet(state);
        HangarRules.BuyItem(state, ItemType.Laser2, 4);
        HangarRules.EquipDrone(state, state.Items[^1].Id, state.Drones[0].Id, ShipType.Lancer);
        HangarRules.EquipPet(state, state.Items[^2].Id, ShipType.Lancer);
        HangarRules.ActivateShip(state, ShipType.Lancer);
        HangarRules.SaveLayout(state);
        var oldIds = state.Items.Select(item => item.Id).ToList();
        var (credits, ammo, laser) = (state.Credits, state.AmmoCount(AmmoType.Standard), state.Skills.XpIn(SkillType.Laser));

        var result = HangarRules.LoseFleet(state);

        Assert.True(result.LoadoutChanged);
        Assert.Equal("death:Starter,Lancer,Laser1x2,Laser2x4", result.Reference);
        Assert.Equal([ShipType.Starter], state.Ships);
        Assert.Equal(ShipType.Starter, state.ActiveShip);
        Assert.Equal(HangarState.StarterLasers, state.Items.Count);
        Assert.All(state.Items, item => Assert.True(item.Type == ItemType.Laser1 && item.IsIn(ShipType.Starter)));
        Assert.Empty(state.Items.Select(item => item.Id).Intersect(oldIds));
        Assert.Equal(HangarError.NothingSaved, HangarRules.RestoreLayout(state).Error);

        // The rest stays, and the ship can be bought again.
        Assert.Equal((credits, ammo, laser), (state.Credits, state.AmmoCount(AmmoType.Standard), state.Skills.XpIn(SkillType.Laser)));
        Assert.Single(state.Drones);
        Assert.NotNull(state.Pet);
        Assert.True(HangarRules.BuyShip(state, ShipType.Lancer).Ok);
    }
}
