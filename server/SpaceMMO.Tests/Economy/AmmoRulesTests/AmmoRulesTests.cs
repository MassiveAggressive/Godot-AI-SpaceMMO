using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class AmmoRulesTests
{
    private static Place HoldOf(HangarState state) => Place.InShip(state.ActiveShip);

    [Fact]
    public void Ammunition_is_bought_only_at_a_station_and_fired_only_out_of_the_hold()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Plasma, 2_000).Ok);
        Assert.Equal((2_000, 0), (state.Here().Count(AmmoType.Plasma), state.AmmoCount(AmmoType.Plasma)));
        Assert.True(HangarRules.BuyAmmo(state, AmmoType.Plasma, 500, intoHold: true).Ok);
        Assert.Equal((2_000, 500), (state.Here().Count(AmmoType.Plasma), state.AmmoCount(AmmoType.Plasma)));

        state.Station = 0;
        Assert.Equal(HangarError.NotDocked, HangarRules.BuyAmmo(state, AmmoType.Plasma, 1, intoHold: true).Error);
        state.Ammo.Clear();
        Assert.Equal(0f, HangarRules.ConsumeAmmo(state, 2)); // what lies at the station does not help
    }

    [Fact]
    public void A_thousand_rounds_or_a_hundred_rockets_take_a_unit()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        state.Ammo.Clear();
        state.Hold.Add(AmmoType.Standard, 1);
        state.Hold.Add(AmmoType.Rocket1, 101);
        Assert.Equal(1 + 2, state.CargoUsed);

        // A full hold still takes what fits into the units begun.
        state.Materials[MaterialType.Iron] = state.CargoRoom;
        state.Here().Add(AmmoType.Standard, 5_000);
        state.Here().Add(AmmoType.Plasma, 5_000);
        Assert.True(StorageRules.Move(state, [], [Goods.Of(AmmoType.Standard)], Hangars.Home, HoldOf(state)).Ok);
        Assert.Equal((1_000, 4_001), (state.AmmoCount(AmmoType.Standard), state.Here().Count(AmmoType.Standard)));
        Assert.Equal(HangarError.HoldFull, StorageRules.Move(state, [], [Goods.Of(AmmoType.Plasma)], Hangars.Home, HoldOf(state)).Error);
        Assert.Equal(0, state.CargoRoom);
        Assert.Equal(state.CargoCapacity, state.CargoUsed);
    }

    [Fact]
    public void At_a_station_the_ship_fills_up_with_what_is_selected_or_set()
    {
        var state = Hangars.Veteran();
        state.Here().Add(AmmoType.Plasma, 12_000);
        state.Here().Add(AmmoType.Dense, 5_000);
        Assert.True(HangarRules.SelectAmmo(state, AmmoType.Plasma).Ok);
        Assert.Equal((10_000, 2_000), (state.AmmoCount(AmmoType.Plasma), state.Here().Count(AmmoType.Plasma)));

        // Set: that much of each, whatever is selected.
        Assert.True(AmmoRules.SetRefill(state, AmmoType.Dense, 3_000).Ok);
        Assert.Equal(3_000, state.AmmoCount(AmmoType.Dense));
        Assert.Equal(10_000, state.FindShip(state.ActiveShip)!.Refill![AmmoType.Plasma]); // the setting starts from what it took until then
        AmmoRules.SetRefill(state, AmmoType.Plasma, 0);
        HangarRules.Take(state, AmmoType.Plasma, 9_000);
        HangarRules.Take(state, AmmoType.Dense, 1_000);
        Assert.Equal([(AmmoType.Dense, 1_000)], AmmoRules.Refill(state).Select(one => (one.Key, one.Value)));
        Assert.Equal(1_000, state.AmmoCount(AmmoType.Plasma));

        AmmoRules.SetRefill(state, 0, 0);
        HangarRules.Take(state, AmmoType.Dense, 1_000);
        Assert.Empty(AmmoRules.Refill(state));
        AmmoRules.SetRefill(state, 0, 1);
        Assert.Null(state.FindShip(state.ActiveShip)!.Refill);
        Assert.Equal(HangarError.InvalidCount, AmmoRules.SetRefill(state, AmmoType.Dense, -1).Error);

        state.Station = 0;
        HangarRules.Take(state, AmmoType.Plasma, 1_000);
        Assert.Empty(AmmoRules.Refill(state)); // nothing out in space
    }

    [Fact]
    public void Changing_ships_the_ammunition_comes_along_unless_the_ship_has_a_setting()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.ActivateShip(state, ShipType.Lancer);
        Assert.Equal(HangarState.StarterAmmo, state.AmmoCount(AmmoType.Standard));
        Assert.Equal(0, state.FindShip(ShipType.Starter)!.Hold.Count(AmmoType.Standard));
        AmmoRules.SetRefill(state, AmmoType.Standard, 4_000);
        HangarRules.ActivateShip(state, ShipType.Starter);
        Assert.Equal(HangarState.StarterAmmo, state.FindShip(ShipType.Lancer)!.Hold.Count(AmmoType.Standard));
        Assert.Equal(0, state.AmmoCount(AmmoType.Standard));
    }

    [Fact]
    public void A_ship_left_with_nothing_to_fire_takes_another_ammunition()
    {
        var state = Hangars.Veteran();
        state.Hold.Ammo.Clear();
        state.Here().Add(AmmoType.Dense, 700);
        Assert.Equal(700, AmmoRules.Refill(state)[AmmoType.Dense]);

        // Not a ship with a setting of its own.
        state.Hold.Ammo.Clear();
        state.Here().Add(AmmoType.Dense, 700);
        AmmoRules.SetRefill(state, 0, 0);
        Assert.Empty(AmmoRules.Refill(state));
    }

    [Fact]
    public void After_a_loss_the_pilot_can_always_fire()
    {
        // From the station, even what is not selected; what is missing there is given.
        var state = Hangars.Veteran();
        state.Here().Add(AmmoType.Dense, 700);
        HangarRules.LoseShip(state);
        Assert.Equal((700, AmmoRules.FreeRounds - 700), (state.AmmoCount(AmmoType.Dense), state.AmmoCount(AmmoType.Standard)));

        // With none there, some for free; it is not added up.
        HangarRules.LoseShip(state);
        Assert.Equal(AmmoRules.FreeRounds, state.AmmoCount(AmmoType.Standard));
        HangarRules.LoseShip(state);
        Assert.Equal(AmmoRules.FreeRounds, state.AmmoCount(AmmoType.Standard));
        Assert.Equal(0, state.Here().Count(AmmoType.Standard));
    }
}
