using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class LauncherRulesTests
{
    [Fact]
    public void Each_ship_has_one_slot_for_each_launcher_kind()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        HangarRules.BuyItem(state, ItemType.RocketLauncher1, 2);
        HangarRules.BuyItem(state, ItemType.MultiLauncher1);
        var launchers = state.Items.Where(i => ItemCatalog.Get(i.Type).IsLauncher).ToList();

        Assert.True(HangarRules.Equip(state, launchers[0].Id, 1).Ok);
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.Equip(state, launchers[1].Id, 1).Error);
        Assert.True(HangarRules.Equip(state, launchers[2].Id, 1).Ok); // its own slot, not a laser's
        Assert.Equal(2, state.ItemsIn(ShipType.Starter, 1).Count(i => ItemCatalog.Get(i.Type).UsesLaserSlot));
        Assert.Equal(2, LoadoutMath.Launchers(state).Count());
    }

    [Fact]
    public void Drones_carry_no_launchers()
    {
        var state = HangarState.CreateStarter(credits: 1_000_000);
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.BuyItem(state, ItemType.RocketLauncher1);
        var launcher = state.Items.Last();
        Assert.Equal(HangarError.NotForDrone, HangarRules.EquipDrone(state, launcher.Id, state.Drones[0].Id, 1).Error);
    }

    [Fact]
    public void Several_items_and_drones_are_bought_at_once()
    {
        var state = HangarState.CreateStarter(credits: 100_000);
        var items = state.Items.Count;
        var result = HangarRules.BuyItem(state, ItemType.Shield1, 3);
        Assert.True(result.Ok);
        Assert.Equal(6000, result.Spent.Credits);
        Assert.Equal(items + 3, state.Items.Count);

        Assert.Equal(HangarError.NotEnoughCredits, HangarRules.BuyDrone(state, DroneType.Spark, 5).Error);
        Assert.True(HangarRules.BuyDrone(state, DroneType.Spark, 4).Ok);
        Assert.Equal(4, state.Drones.Count);
        Assert.Equal(HangarError.TooManyDrones, HangarRules.BuyDrone(state, DroneType.Spark, HangarRules.MaxDrones).Error);
        Assert.Equal(HangarError.InvalidCount, HangarRules.BuyItem(state, ItemType.Shield1, -1).Error);
        Assert.Equal(HangarError.InvalidCount,
            HangarRules.BuyItem(state, ItemType.Shield1, HangarRules.MaxItemsPerPurchase + 1).Error);
    }

    [Fact]
    public void The_inventory_has_no_item_limit()
    {
        var state = HangarState.CreateStarter(credits: 10_000_000);
        for (var i = 0; i < 3; i++)
            Assert.True(HangarRules.BuyItem(state, ItemType.Laser1, HangarRules.MaxItemsPerPurchase).Ok);
        Assert.True(state.Items.Count > 3 * HangarRules.MaxItemsPerPurchase);
    }

    [Fact]
    public void Rockets_are_selected_and_used_apart_from_laser_ammunition()
    {
        var state = HangarState.CreateStarter(credits: 10_000);
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Rocket2, 5).Ok);
        Assert.Equal(125, 10_000 - state.Credits);
        HangarRules.SelectAmmo(state, AmmoType.Rocket2);
        Assert.Equal(AmmoType.Rocket2, state.SelectedRocket);
        Assert.Equal(AmmoType.Standard, state.SelectedAmmo);

        Assert.Equal(3, HangarRules.ConsumeRockets(state, 3));
        Assert.Equal(2, HangarRules.ConsumeRockets(state, 4));
        Assert.Equal(0, HangarRules.ConsumeRockets(state, 1));
        Assert.Equal(0, state.AmmoCount(AmmoType.Rocket2));
    }

    [Fact]
    public void A_saved_hangar_selects_rockets_it_has()
    {
        var state = HangarState.CreateStarter(credits: 10_000);
        HangarRules.BuyAmmo(state, AmmoType.Rocket3, 10);
        Assert.Equal(AmmoType.Rocket1, state.SelectedRocket);
        state.Normalize();
        Assert.Equal(AmmoType.Rocket3, state.SelectedRocket);
        Assert.False(state.PickRocketInStock());
    }
}
