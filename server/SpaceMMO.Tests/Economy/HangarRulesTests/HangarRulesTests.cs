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
        Assert.Equal(30f, stats.Speed);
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
        Assert.Equal(2000, result.CreditsSpent);
        Assert.Equal(500, state.Credits);
        Assert.Null(state.Items[^1].EquippedOn); // bought into storage
        Assert.Equal(HangarError.UnknownItem, HangarRules.BuyItem(state, (ItemType)99).Error);
    }

    [Fact]
    public void Equipping_respects_the_slots_of_each_kind()
    {
        var state = HangarState.CreateStarter(credits: 100_000);
        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        Assert.Equal(HangarError.NoFreeSlot, HangarRules.Equip(state, laser.Id).Error); // 2 of 2 laser slots used

        HangarRules.BuyItem(state, ItemType.Engine1);
        var engine = state.Items[^1];
        var equipped = HangarRules.Equip(state, engine.Id); // 1 of 2 generator slots used
        Assert.True(equipped.LoadoutChanged);
        Assert.Equal(32f, LoadoutMath.Compute(state).Speed);

        var oldLaser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        Assert.True(HangarRules.Unequip(state, oldLaser.Id).Ok);
        Assert.True(HangarRules.Equip(state, laser.Id).Ok);
        Assert.Equal(45 + 60, LoadoutMath.Compute(state).LaserDamageMin);
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.Equip(state, laser.Id).Error);
        Assert.Equal(HangarError.NotEquipped, HangarRules.Unequip(state, oldLaser.Id).Error);
        Assert.Equal(HangarError.NotOwned, HangarRules.Equip(state, 999).Error);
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
            Assert.Equal(500 * level, result.CreditsSpent);
            spent += result.CreditsSpent;
        }
        Assert.Equal(HangarError.MaxLevel, HangarRules.Upgrade(state, shield.Id).Error);
        Assert.Equal(1_000_000 - spent, state.Credits);
        Assert.Equal(2600, LoadoutMath.Compute(state).MaxShield); // +30%
    }

    [Fact]
    public void Ships_are_bought_once_and_keep_their_own_equipment()
    {
        var state = HangarState.CreateStarter(credits: 15_000);
        Assert.Equal(HangarError.NotOwned, HangarRules.ActivateShip(state, ShipType.Lancer).Error);
        Assert.True(HangarRules.BuyShip(state, ShipType.Lancer).Ok);
        Assert.Equal(5_000, state.Credits);
        Assert.Equal(HangarError.AlreadyOwned, HangarRules.BuyShip(state, ShipType.Lancer).Error);
        Assert.Equal(HangarError.UnknownShip, HangarRules.BuyShip(state, ShipType.Marauder).Error);

        Assert.True(HangarRules.ActivateShip(state, ShipType.Lancer).LoadoutChanged);
        var bare = LoadoutMath.Compute(state);
        Assert.Equal(8000, bare.MaxHull);
        Assert.Equal(0, bare.LaserDamageMax);

        // Moving a laser from the starter to the active Lancer.
        var laser = state.ItemsOn(ShipType.Starter).First(i => i.Type == ItemType.Laser1);
        Assert.True(HangarRules.Equip(state, laser.Id).Ok);
        Assert.Equal(ShipType.Lancer, laser.EquippedOn);
        Assert.Single(state.ItemsOn(ShipType.Starter), i => i.Type == ItemType.Laser1);
    }

    [Fact]
    public void Ammunition_is_used_per_laser_and_falls_back_to_standard()
    {
        var state = HangarState.CreateStarter(credits: 100);
        Assert.Equal(HangarError.UnknownAmmo, HangarRules.BuyAmmo(state, AmmoType.Standard, 10).Error);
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
        Assert.Equal(1f, HangarRules.ConsumeAmmo(state, lasers));
        Assert.Equal(int.MaxValue, state.AmmoCount(AmmoType.Standard));
    }
}
