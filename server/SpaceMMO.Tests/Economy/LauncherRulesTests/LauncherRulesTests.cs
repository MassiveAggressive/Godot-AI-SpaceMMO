using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class LauncherRulesTests
{
    [Fact]
    public void Weapon_slots_take_lasers_and_launchers_in_any_mix()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        HangarRules.BuyItem(state, ItemType.RocketLauncher1, 4);
        var launchers = state.Items.Where(i => ItemCatalog.Get(i.Type).IsLauncher).ToList();

        // 3 weapon slots, 2 of them with the starter's lasers.
        Assert.True(HangarRules.Equip(state, launchers[0].Id).Ok);
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.Equip(state, launchers[1].Id).Error);
        foreach (var laser in state.Items.Where(i => ItemCatalog.Get(i.Type).IsLaser).ToList())
            Assert.True(HangarRules.Unequip(state, laser.Id).Ok);
        Assert.True(HangarRules.Equip(state, launchers[1].Id).Ok);
        Assert.True(HangarRules.Equip(state, launchers[2].Id).Ok);
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.Equip(state, launchers[3].Id).Error);
        Assert.Equal(3, LoadoutMath.Launchers(state).Count());
        Assert.Equal(0, LoadoutMath.LaserCount(state));
    }

    [Fact]
    public void Launchers_load_as_long_as_the_slowest_of_them()
    {
        var state = Hangars.Veteran(credits: 1_000_000).Without(SkillType.QuickLoading);
        Assert.Equal(0, LoadoutMath.LauncherReloadMs(state));
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.ActivateShip(state, ShipType.Lancer);
        HangarRules.BuyItem(state, ItemType.RocketLauncher2);
        HangarRules.Equip(state, state.Items[^1].Id);
        Assert.Equal(ItemCatalog.Get(ItemType.RocketLauncher2).ReloadMs, LoadoutMath.LauncherReloadMs(state));
        HangarRules.BuyItem(state, ItemType.RocketLauncher1);
        HangarRules.Equip(state, state.Items[^1].Id);
        Assert.Equal(ItemCatalog.Get(ItemType.RocketLauncher1).ReloadMs, LoadoutMath.LauncherReloadMs(state));
    }

    [Fact]
    public void Drones_carry_no_launchers()
    {
        var state = Hangars.VeteranWithHelpers(credits: 1_000_000);
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyItem(state, ItemType.RocketLauncher1);
        var launcher = state.Items.Last();
        Assert.Equal(HangarError.NotForDrone, HangarRules.EquipDrone(state, launcher.Id, state.Drones[0].Id).Error);
    }

    [Fact]
    public void Several_items_and_drones_are_bought_at_once()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000);
        var items = state.Items.Count;
        var result = HangarRules.BuyItem(state, ItemType.Laser1, 3);
        Assert.True(result.Ok);
        Assert.Equal(6000, result.Spent.Credits);
        Assert.Equal(items + 3, state.Items.Count);

        Assert.Equal(HangarError.NotEnoughCredits, HangarRules.BuyDrone(state, DroneType.Spark, 5).Error);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Spark, 4).Ok);
        HangarRules.SetShipDrone(state, 0, true);
        Assert.Equal(4, state.Drones.Count);
        Assert.Equal(HangarError.InvalidCount, HangarRules.BuyDrone(state, DroneType.Spark, HangarRules.MaxItemsPerPurchase + 1).Error);
        Assert.Equal(HangarError.InvalidCount, HangarRules.BuyItem(state, ItemType.Laser1, -1).Error);
        Assert.Equal(HangarError.InvalidCount,
            HangarRules.BuyItem(state, ItemType.Laser1, HangarRules.MaxItemsPerPurchase + 1).Error);
    }

    [Fact]
    public void The_inventory_has_no_item_limit()
    {
        var state = Hangars.VeteranWithHelpers(credits: 10_000_000);
        for (var i = 0; i < 3; i++)
            Assert.True(HangarRules.BuyItem(state, ItemType.Laser1, HangarRules.MaxItemsPerPurchase).Ok);
        Assert.True(state.Items.Count > 3 * HangarRules.MaxItemsPerPurchase);
    }

    [Fact]
    public void Rockets_are_selected_and_used_apart_from_laser_ammunition()
    {
        var state = Hangars.VeteranWithHelpers(credits: 10_000);
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Rocket2, 5, intoHold: true).Ok);
        Assert.Equal(125, 10_000 - state.Credits);
        HangarRules.SelectAmmo(state, AmmoType.Rocket2);
        Assert.Equal(AmmoType.Rocket2, state.SelectedRocket);
        Assert.Equal(AmmoType.Standard, state.SelectedAmmo);

        Assert.Equal(3, HangarRules.Take(state, state.SelectedRocket, 3));
        Assert.Equal(2, HangarRules.Take(state, state.SelectedRocket, 4));
        Assert.Equal(0, HangarRules.Take(state, state.SelectedRocket, 1));
        Assert.Equal(0, state.AmmoCount(AmmoType.Rocket2));
    }

    [Fact]
    public void A_saved_hangar_selects_rockets_it_has()
    {
        var state = Hangars.VeteranWithHelpers(credits: 10_000);
        HangarRules.BuyAmmo(state, AmmoType.Rocket3, 10, intoHold: true);
        Assert.Equal(AmmoType.Rocket1, state.SelectedRocket);
        state.Normalize();
        Assert.Equal(AmmoType.Rocket3, state.SelectedRocket);
        Assert.False(state.PickRocketInStock());
    }
}
