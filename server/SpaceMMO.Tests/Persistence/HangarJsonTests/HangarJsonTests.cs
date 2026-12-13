using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class HangarJsonTests
{
    [Fact]
    public void Hangar_round_trips_without_credits()
    {
        var state = HangarState.CreateStarter(credits: 50_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.ActivateShip(state, ShipType.Lancer);
        HangarRules.BuyAmmo(state, AmmoType.Plasma, 100);
        HangarRules.SelectAmmo(state, AmmoType.Plasma);
        state.Items[0].Level = 3;

        var json = HangarJson.Write(state);
        Assert.DoesNotContain("50000", json);
        Assert.Equal(50_000 - 10_000 - 500, state.Credits); // unchanged by writing

        var read = HangarJson.Read(json, credits: 777);
        Assert.Equal(777, read.Credits);
        Assert.Equal(ShipType.Lancer, read.ActiveShip);
        Assert.Equal([ShipType.Starter, ShipType.Lancer], read.Ships);
        Assert.Equal(100, read.AmmoCount(AmmoType.Plasma));
        Assert.Equal(AmmoType.Plasma, read.SelectedAmmo);
        Assert.Equal(3, read.Items[0].Level);
        Assert.Equal([ShipType.Starter], read.Items[0].Ships1);
        Assert.DoesNotContain("EquippedOn", json);
        Assert.DoesNotContain("\"Ship1\"", json);
        Assert.DoesNotContain("ActiveItems", json); // worked out, not stored
        Assert.DoesNotContain("IsStored", json);
        Assert.Equal(state.NextItemId, read.NextItemId);
    }

    [Fact]
    public void Missing_hangar_is_the_starter_kit()
    {
        var read = HangarJson.Read(null, credits: 5);
        Assert.Equal(5, read.Credits);
        Assert.Equal(3, read.ItemsOn(ShipType.Starter).Count());
    }

    [Fact]
    public void Hangars_saved_before_configurations_keep_their_items_in_configuration_1()
    {
        var json = """{"ActiveShip":1,"Ships":[1],"Items":[{"Id":1,"Type":1,"Level":0,"EquippedOn":1}],"NextItemId":2}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal(1, state.ActiveConfig);
        Assert.Single(state.ActiveItems);
        Assert.Equal([ShipType.Starter], state.Items[0].Ships1);
        Assert.Empty(state.Items[0].Ships2);
        Assert.Null(state.Items[0].EquippedOn);
    }

    [Fact]
    public void Hangars_saved_with_one_ship_per_configuration_move_to_the_shared_pool()
    {
        var json = """{"ActiveShip":3,"Ships":[1,3],"Items":[{"Id":1,"Type":1,"Level":0,"Ship1":1,"Ship2":3,"Drone1":null,"Drone2":null},{"Id":2,"Type":1,"Level":0,"Ship1":null,"Ship2":null,"Drone1":5,"Drone2":null}],"Drones":[{"Id":5,"Type":1}],"NextItemId":6,"ActiveConfig":2}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal([ShipType.Starter], state.Items[0].Ships1);
        Assert.Equal([ShipType.Bastion], state.Items[0].Ships2);
        Assert.Empty(state.Items[1].Ships1);
        Assert.Equal(5, state.Items[1].Drone1);
        Assert.Null(state.Items[0].Ship1);
        Assert.Single(state.ActiveItems);
    }
}
