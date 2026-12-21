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
        Assert.Equal([ShipType.Starter], read.Items[0].ShipsOn(1));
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
    public void Hangars_saved_before_configurations_keep_their_items_in_configuration_1()
    {
        var json = """{"ActiveShip":1,"Ships":[1],"Items":[{"Id":1,"Type":1,"Level":0,"EquippedOn":1}],"NextItemId":2}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal(1, state.ActiveConfig);
        Assert.Single(state.ActiveItems);
        Assert.Equal([ShipType.Starter], state.Items[0].ShipsOn(1));
        Assert.Empty(state.Items[0].ShipsOn(2));
        Assert.Null(state.Items[0].EquippedOn);
    }

    [Fact]
    public void Hangars_saved_with_one_layout_per_ship_get_it_in_both_configurations()
    {
        var json = """{"ActiveShip":1,"Ships":[1,3],"Items":[{"Id":1,"Type":1,"Level":0,"Fits":[{"Ship":1},{"Ship":3,"Drone":5}]},{"Id":2,"Type":1,"Level":0,"Fits":[{"Ship":1,"Pet":true}]}],"Drones":[{"Id":5,"Type":1}],"Pet":{"Level":0},"NextItemId":6,"SavedLayout":[{"Id":1,"Fits":[{"Ship":3}]}]}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal(1, state.ActiveConfig);
        foreach (var config in new[] { 1, 2 })
        {
            Assert.Equal([ShipType.Starter], state.Items[0].ShipsOn(config));
            Assert.Equal(5, state.Items[0].DroneIn(ShipType.Bastion, config));
            Assert.True(state.Items[1].IsOnPet(ShipType.Starter, config));
            Assert.Equal(ShipType.Bastion, Assert.Single(state.SavedLayout![0].FitsIn(config)).Ship);
        }
        Assert.Null(state.Items[0].Fits);
        var written = HangarJson.Write(state);
        Assert.DoesNotContain("\"Fits\"", written);
    }

    [Fact]
    public void Hangars_saved_with_one_ship_per_configuration_move_to_the_shared_pool()
    {
        var json = """{"ActiveShip":3,"Ships":[1,3],"Items":[{"Id":1,"Type":1,"Level":0,"Ship1":1,"Ship2":3,"Drone1":null,"Drone2":null},{"Id":2,"Type":1,"Level":0,"Ship1":null,"Ship2":null,"Drone1":5,"Drone2":null}],"Drones":[{"Id":5,"Type":1}],"NextItemId":6,"ActiveConfig":2}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal([ShipType.Starter], state.Items[0].ShipsOn(1));
        Assert.Equal([ShipType.Bastion], state.Items[0].ShipsOn(2));
        Assert.Empty(state.Items[1].ShipsOn(1));
        Assert.Equal(5, state.Items[1].DroneIn(ShipType.Starter, 1));
        Assert.Null(state.Items[0].Ship1);
        Assert.Single(state.ActiveItems);
    }

    [Fact]
    public void Hangars_saved_with_drones_and_pet_shared_by_all_ships_give_each_ship_the_same_layout()
    {
        var json = """{"ActiveShip":3,"Ships":[1,3],"Items":[{"Id":1,"Type":1,"Level":0,"Ships1":[1,3],"Ships2":[]},{"Id":2,"Type":1,"Level":0,"Ships1":[],"Ships2":[],"Drone1":5},{"Id":3,"Type":1,"Level":0,"Ships1":[],"Ships2":[],"Pet2":true}],"Drones":[{"Id":5,"Type":1}],"Pet":{"Level":0},"NextItemId":6,"SavedLayout":[{"Id":2,"Ships1":[],"Ships2":[],"Drone2":5}]}""";
        var state = HangarJson.Read(json, credits: 0);
        Assert.Equal([ShipType.Starter, ShipType.Bastion], state.Items[0].ShipsOn(1));
        foreach (var ship in new[] { ShipType.Starter, ShipType.Bastion })
        {
            Assert.Equal(5, state.Items[1].DroneIn(ship, 1));
            Assert.True(state.Items[2].IsOnPet(ship, 2));
            Assert.Equal(5, state.SavedLayout![0].Fits2.Single(fit => fit.Ship == ship).Drone);
        }
        var written = HangarJson.Write(state);
        Assert.DoesNotContain("Ships1", written);
        Assert.DoesNotContain("Pet2", written);
    }
}
