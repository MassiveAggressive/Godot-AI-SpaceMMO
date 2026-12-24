using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class HangarJsonTests
{
    [Fact]
    public void Hangar_round_trips_without_credits()
    {
        var state = Hangars.Veteran(credits: 50_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.ActivateShip(state, ShipType.Lancer);
        HangarRules.BuyAmmo(state, AmmoType.Plasma, 100);
        HangarRules.SelectAmmo(state, AmmoType.Plasma);
        state.Skills.Mastery[ItemType.Laser1] = 300.5;

        var json = HangarJson.Write(state);
        Assert.DoesNotContain("50000", json);
        Assert.Equal(50_000 - 10_000 - 500, state.Credits); // unchanged by writing

        var read = HangarJson.Read(json, credits: 777);
        Assert.Equal(777, read.Credits);
        Assert.Equal(ShipType.Lancer, read.ActiveShip);
        Assert.Equal([ShipType.Starter, ShipType.Lancer], read.Ships.Select(owned => owned.Type));
        Assert.Equal(100, read.AmmoCount(AmmoType.Plasma));
        Assert.Equal(AmmoType.Plasma, read.SelectedAmmo);
        Assert.Equal(300.5, read.Skills.Mastery[ItemType.Laser1]);
        Assert.Equal([ShipType.Starter], read.Items[0].ShipsOn());
        Assert.DoesNotContain("ActiveItems", json); // worked out, not stored
        Assert.DoesNotContain("IsStored", json);
        Assert.DoesNotContain("AllLinesOpen", json);
        Assert.Equal(state.NextItemId, read.NextItemId);
    }

    [Fact]
    public void Missing_hangar_is_the_starter_kit()
    {
        var read = HangarJson.Read(null, credits: 5);
        Assert.Equal(5 + HangarState.StarterCredits, read.Credits);
        Assert.Equal(3, read.ItemsOn(ShipType.Starter).Count());
    }
}
