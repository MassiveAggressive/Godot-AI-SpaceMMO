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
        Assert.Equal([ShipType.Starter], read.Items[0].ShipsOn());
        Assert.DoesNotContain("EquippedOn", json);
        Assert.DoesNotContain("Ships1", json);
        Assert.DoesNotContain("Drone1", json);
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
    public void Hangars_saved_before_configurations_keep_their_items()
    {
        var json = """{"ActiveShip":1,"Ships":[1],"Items":[{"Id":1,"Type":1,"Level":0,"EquippedOn":1}],"NextItemId":2}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Null(state.ActiveConfig);
        Assert.Single(state.ActiveItems);
        Assert.Equal([ShipType.Starter], state.Items[0].ShipsOn());
        Assert.Null(state.Items[0].EquippedOn);
    }

    [Fact]
    public void Hangars_saved_with_one_ship_per_configuration_keep_the_one_in_use()
    {
        var json = """{"ActiveShip":3,"Ships":[1,3],"Items":[{"Id":1,"Type":1,"Level":0,"Ship1":1,"Ship2":3,"Drone1":null,"Drone2":null},{"Id":2,"Type":1,"Level":0,"Ship1":null,"Ship2":null,"Drone1":5,"Drone2":null}],"Drones":[{"Id":5,"Type":1}],"NextItemId":6,"ActiveConfig":2}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal([ShipType.Bastion], state.Items[0].ShipsOn()); // configuration 2 was in use
        Assert.True(state.Items[1].IsStored); // it was on a drone in configuration 1 only
        Assert.Null(state.Items[0].Ship1);
        Assert.Single(state.ActiveItems);
    }

    [Fact]
    public void Hangars_saved_with_drones_and_pet_shared_by_all_ships_give_each_ship_the_same_layout()
    {
        var json = """{"ActiveShip":3,"Ships":[1,3],"Items":[{"Id":1,"Type":1,"Level":0,"Ships1":[1,3],"Ships2":[]},{"Id":2,"Type":1,"Level":0,"Ships1":[],"Ships2":[],"Drone1":5},{"Id":3,"Type":1,"Level":0,"Ships1":[],"Ships2":[],"Pet1":true}],"Drones":[{"Id":5,"Type":1}],"Pet":{"Level":0},"NextItemId":6,"SavedLayout":[{"Id":2,"Ships1":[],"Ships2":[],"Drone1":5}]}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal([ShipType.Starter, ShipType.Bastion], state.Items[0].ShipsOn());
        foreach (var ship in new[] { ShipType.Starter, ShipType.Bastion })
        {
            Assert.Equal(5, state.Items[1].DroneIn(ship));
            Assert.True(state.Items[2].IsOnPet(ship));
            Assert.Equal(5, state.SavedLayout![0].Fits.Single(fit => fit.Ship == ship).Drone);
        }
        var written = HangarJson.Write(state);
        Assert.DoesNotContain("Ships1", written);
        Assert.DoesNotContain("Pet1", written);
        Assert.DoesNotContain("Fits1", written);
        Assert.DoesNotContain("ActiveConfig", written);
    }

    [Fact]
    public void Hangars_saved_with_two_layouts_per_ship_keep_the_configuration_in_use()
    {
        var json = """{"ActiveShip":1,"Ships":[1],"Items":[{"Id":1,"Type":1,"Level":0,"Fits1":[{"Ship":1}],"Fits2":[]},{"Id":2,"Type":1,"Level":0,"Fits1":[],"Fits2":[{"Ship":1,"Pet":true}]}],"Pet":{"Level":0},"NextItemId":3,"ActiveConfig":2,"SavedLayout":[{"Id":1,"Fits1":[],"Fits2":[{"Ship":1}]}]}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.True(state.Items[0].IsStored);
        Assert.True(state.Items[1].IsOnPet(ShipType.Starter));
        Assert.True(state.SavedLayout![0].Fits.Single().OnShip);
        var again = HangarJson.Read(HangarJson.Write(state), credits: 0);
        Assert.True(again.Items[1].IsOnPet(ShipType.Starter));
        Assert.True(again.Items[0].IsStored);
    }
}
