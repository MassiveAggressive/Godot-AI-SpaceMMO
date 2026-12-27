using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

/// <summary>Power and CPU: which of a ship's items are online (<see cref="Fitting"/>).</summary>
public class FittingTests
{
    /// <summary>A pilot who may use everything, flying <paramref name="ship"/> with these fitted in this order.</summary>
    private static (HangarState State, OwnedItem[] Items) Fly(ShipType ship, params ItemType[] items)
    {
        var state = Hangars.Veteran(credits: 100_000_000);
        state.Eter = 1_000_000;
        HangarRules.UnequipAll(state);
        if (ship != ShipType.Starter)
        {
            Assert.True(HangarRules.BuyShip(state, ship).Ok);
            Assert.True(HangarRules.ActivateShip(state, ship).Ok);
        }
        return (state, items.Select(type => Buy(state, type)).ToArray());
    }

    private static OwnedItem Buy(HangarState state, ItemType type)
    {
        Assert.True(HangarRules.BuyItem(state, type).Ok);
        Assert.True(HangarRules.Equip(state, state.Items[^1].Id).Ok);
        return state.Items[^1];
    }

    private static int[] Online(HangarState state) => Fitting.Of(state, state.ActiveShip).Online.Order().ToArray();

    [Fact]
    public void Every_item_needs_power_and_cpu_and_every_player_ship_has_some()
    {
        Assert.All(ItemCatalog.All, type => Assert.True(ItemCatalog.Get(type) is { Power: > 0, Cpu: > 0 }));
        Assert.All(ShipCatalog.PlayerShips, ship => Assert.True(ShipCatalog.Get(ship) is { Power: > 0, Cpu: > 0 }));
        foreach (var category in ItemCatalog.All.GroupBy(type => ItemCatalog.Get(type).Category))
        {
            var line = category.Select(ItemCatalog.Get).ToList();
            for (var i = 1; i < line.Count; i++) Assert.True(line[i].Power > line[i - 1].Power && line[i].Cpu > line[i - 1].Cpu);
        }
    }

    [Theory]
    [InlineData(ShipType.Starter, ItemType.Laser1, ItemType.Laser5)]
    [InlineData(ShipType.Lancer, ItemType.Laser2, ItemType.Laser3)]
    [InlineData(ShipType.Bastion, ItemType.Laser3, ItemType.Laser5)]
    [InlineData(ShipType.Falcon, ItemType.Laser5, ItemType.Laser6)]
    [InlineData(ShipType.Titan, ItemType.Laser6, ItemType.Laser4)]
    [InlineData(ShipType.Admiral, ItemType.Laser4, ItemType.RocketLauncher3)]
    [InlineData(ShipType.Mole, ItemType.MiningLaser2, ItemType.MiningLaser3)]
    [InlineData(ShipType.Mule, ItemType.MiningLaser3, ItemType.MiningLaser4)]
    [InlineData(ShipType.Mammoth, ItemType.MiningLaser4, ItemType.Laser5)]
    public void A_ship_feeds_its_slots_full_of_its_own_class_but_not_of_stronger_things(ShipType ship, ItemType own, ItemType stronger)
    {
        var slots = ShipCatalog.Get(ship).WeaponSlots;
        var (full, _) = Fly(ship, Enumerable.Repeat(own, slots).ToArray());
        Assert.Equal(slots, Online(full).Length);
        Assert.False(Fitting.Of(full, ship).AnyOffline);

        var (tooMuch, _) = Fly(ship, Enumerable.Repeat(stronger, slots).ToArray());
        Assert.InRange(Online(tooMuch).Length, 1, slots - 1);
        Assert.True(Fitting.Of(tooMuch, ship).AnyOffline);
    }

    [Fact]
    public void Items_come_online_in_the_order_fitted_and_the_rest_wait_until_others_come_off()
    {
        // The Lancer has 150 power and CPU; an LZ-4 needs 38 and 35.
        var (state, items) = Fly(ShipType.Lancer, ItemType.Laser5, ItemType.Laser5, ItemType.Laser5, ItemType.Laser5);
        Assert.Equal(items[..3].Select(item => item.Id), Online(state));
        var fitting = Fitting.Of(state, ShipType.Lancer);
        Assert.Equal((114, 105, 152, 140), (fitting.PowerUsed, fitting.CpuUsed, fitting.PowerFitted, fitting.CpuFitted));

        // Offline it does nothing: no damage, no round of ammunition.
        Assert.Equal(3, LoadoutMath.LaserCount(state));
        Assert.Equal(3, LoadoutMath.ShipLasers(state).Count());
        Assert.Equal(3 * 88 * state.Bonus(BonusKind.LaserDamage), LoadoutMath.Compute(state).LaserDamageMin, 1f);

        // A smaller one fitted after it still finds room.
        var small = Buy(state, ItemType.Laser3);
        Assert.Contains(small.Id, Online(state));
        Assert.DoesNotContain(items[3].Id, Online(state));

        // Taking an online one off brings the offline one online; put back, that one comes last.
        Assert.True(HangarRules.Unequip(state, items[0].Id).LoadoutChanged);
        Assert.Contains(items[3].Id, Online(state));
        Assert.True(HangarRules.Equip(state, items[0].Id).Ok);
        Assert.Equal(items[0], Fitting.Fitted(state, ShipType.Lancer)[^1]);
        Assert.DoesNotContain(items[0].Id, Online(state));
    }

    [Fact]
    public void Launchers_and_mining_tools_offline_do_not_work_either()
    {
        var (state, items) = Fly(ShipType.Lancer, Enumerable.Repeat(ItemType.RocketLauncher3, 5).ToArray());
        Assert.Equal(items[..2], LoadoutMath.Launchers(state));
        (state, items) = Fly(ShipType.Lancer, Enumerable.Repeat(ItemType.MiningLaser4, 5).ToArray());
        Assert.Equal(items[..3], MiningMath.Tools(state));
    }

    [Fact]
    public void Drones_and_the_pet_run_on_their_own_power()
    {
        var (state, _) = Fly(ShipType.Bastion, ItemType.Laser4);
        HangarRules.BuyDrone(state, DroneType.Guardian);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        HangarRules.BuyItem(state, ItemType.Laser4, 4);
        var bought = state.Items.TakeLast(4).ToList();
        foreach (var laser in bought.Take(3)) Assert.True(HangarRules.EquipDrone(state, laser.Id, state.Drones[0].Id).Ok);
        Assert.True(HangarRules.EquipPet(state, bought[3].Id).Ok);
        Assert.Equal(52, Fitting.Of(state, ShipType.Bastion).PowerFitted);
        Assert.Equal(4, LoadoutMath.LaserCount(state));
        Assert.Single(LoadoutMath.PetItems(state));
    }

    [Fact]
    public void What_the_skills_do_not_allow_takes_no_power()
    {
        var (state, items) = Fly(ShipType.Lancer, ItemType.Laser4, ItemType.Laser4, ItemType.Laser4);
        Assert.Equal(items[..2].Select(item => item.Id), Online(state));
        var laser = Buy(state, ItemType.Laser1);
        state.Skills.Set(SkillType.Laser, 0);
        Assert.Equal([laser.Id], Online(state));
        Assert.Equal(20, Fitting.Of(state, ShipType.Lancer).PowerFitted);
    }

    [Fact]
    public void The_order_is_each_ships_own_and_a_saved_fitting_keeps_it()
    {
        var (state, items) = Fly(ShipType.Lancer, ItemType.Laser6, ItemType.Laser6, ItemType.Laser6, ItemType.Laser6);
        HangarRules.BuyItem(state, ItemType.Laser6, 3);
        var others = state.Items.TakeLast(3).ToArray();
        foreach (var item in others.Reverse()) Assert.True(HangarRules.Equip(state, item.Id, ShipType.Starter).Ok);
        var lancer = Online(state);
        var starter = Fitting.Of(state, ShipType.Starter).Online.Order().ToArray();
        Assert.Equal(items[..3].Select(item => item.Id), lancer);
        Assert.Equal(others[1..].Select(item => item.Id), starter);

        var (onLancer, onStarter) = (state.Keep(), state.Keep(ShipType.Starter));
        HangarRules.UnequipAll(state);
        HangarRules.UnequipAll(state, ShipType.Starter);
        Assert.True(SavedFittingRules.Apply(state, onLancer).Ok); // the ship flown
        Assert.True(SavedFittingRules.Apply(state, onStarter, ShipType.Starter).Ok);
        Assert.Equal(lancer, Online(state));
        Assert.Equal(starter.Length, Fitting.Of(state, ShipType.Starter).Online.Count); // which of three equal lasers goes first is all the same
    }

    [Fact]
    public void A_lost_ship_bought_again_has_the_same_items_online()
    {
        var (state, items) = Fly(ShipType.Lancer, ItemType.Laser2, ItemType.Laser6, ItemType.Laser6, ItemType.Laser6, ItemType.Laser6);
        HangarRules.Unequip(state, items[1].Id);
        HangarRules.Equip(state, items[1].Id); // fitted last now
        var online = Online(state);
        HangarRules.LoseShip(state);
        Assert.True(HangarRules.Rebuy(state, state.Losses[0].Id).Ok);
        Assert.Equal(ShipType.Lancer, state.ActiveShip);
        Assert.Equal(online, Online(state));
    }

    [Fact]
    public void A_pilot_left_with_the_starter_ship_gets_three_lasers_that_all_work()
    {
        var (state, items) = Fly(ShipType.Lancer);
        HangarRules.UnequipAll(state, ShipType.Starter);
        HangarRules.BuyItem(state, ItemType.Laser4, 3);
        HangarRules.BuyItem(state, ItemType.Laser2);
        Assert.Empty(items);
        HangarRules.LoseShip(state);
        Assert.Equal(ShipType.Starter, state.ActiveShip);
        // An EL-1 (52) leaves room for two small ones, not for another: LZ-2 (25) and LZ-1 (20) from the inventory.
        Assert.Equal([ItemType.Laser4, ItemType.Laser2, ItemType.Laser1], Fitting.Fitted(state, ShipType.Starter).Select(item => item.Type));
        Assert.Equal(HangarState.StarterLasers, state.ActiveItems.Count());
        Assert.Equal(2 + 3 + 1, state.Items.Count); // nothing given for free
    }
}
