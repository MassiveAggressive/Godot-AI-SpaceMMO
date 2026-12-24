using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>Several ships of a model, and drones and the pet put with each ship.</summary>
public class OwnedShipTests
{
    /// <summary>A veteran with two Lancers; returns their ids.</summary>
    private static (HangarState State, ShipId First, ShipId Second) TwoLancers()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        Assert.True(HangarRules.BuyShip(state, ShipType.Lancer).Ok);
        Assert.True(HangarRules.BuyShip(state, ShipType.Lancer).Ok);
        return (state, state.Ships[1].Id, state.Ships[2].Id);
    }

    [Fact]
    public void Ships_of_a_model_are_told_apart_with_layouts_of_their_own()
    {
        var (state, first, second) = TwoLancers();
        Assert.Equal((ShipId)ShipType.Lancer, first);
        Assert.NotEqual(first, second);
        Assert.Equal(["Mızrak", "Mızrak 2"], [state.ShipName(first), state.ShipName(second)]);
        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        Assert.True(HangarRules.Equip(state, laser.Id, second).Ok);
        Assert.Empty(state.ItemsOn(first));
        Assert.True(HangarRules.ActivateShip(state, second).LoadoutChanged);
        Assert.Equal(ShipType.Lancer, state.ActiveType);
        Assert.Contains(laser, state.ActiveItems);
        Assert.True(HangarRules.ActivateShip(state, first).LoadoutChanged);
        Assert.Empty(state.ActiveItems);

        HangarRules.ActivateShip(state, second);
        HangarRules.LoseShip(state);
        Assert.True(state.Owns(first));
        Assert.False(state.Owns(second));
        Assert.True(HangarRules.Rebuy(state, state.Losses[0].Id).Ok);
        Assert.Equal(second, state.ActiveShip);
        Assert.True(state.Items.Single(item => item.Type == ItemType.Laser2).IsIn(second));
    }

    [Fact]
    public void Drones_and_the_pet_fly_only_with_the_ships_they_are_put_with()
    {
        var (state, first, second) = TwoLancers();
        HangarRules.BuyDrone(state, DroneType.Spark, 3);
        HangarRules.BuyPet(state);
        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        HangarRules.ActivateShip(state, first);
        Assert.Empty(state.FlyingDrones);
        Assert.False(state.CanUsePet);
        Assert.Equal(HangarError.DroneNotOnShip, HangarRules.EquipDrone(state, laser.Id, state.Drones[0].Id).Error);
        Assert.Equal(HangarError.PetNotOnShip, HangarRules.EquipPet(state, laser.Id).Error);

        Assert.True(HangarRules.SetShipDrone(state, state.Drones[0].Id, true, first).LoadoutChanged);
        Assert.False(HangarRules.SetShipDrone(state, 0, true, second).LoadoutChanged); // all of them, on a ship not flown
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.SetShipDrone(state, state.Drones[0].Id, true).Error);
        Assert.Equal([1, 3], [state.DronesOf(first).Count(), state.DronesOf(second).Count()]);
        Assert.Single(state.FlyingDrones);
        Assert.True(HangarRules.SetShipPet(state, true).Ok);
        Assert.True(state.CanUsePet);
        Assert.False(state.HasPet(second));

        // Off the ship its items come back; what it does on another ship stays.
        Assert.True(HangarRules.EquipDrone(state, laser.Id, state.Drones[0].Id, first).Ok);
        Assert.True(HangarRules.EquipDrone(state, laser.Id, state.Drones[1].Id, second).Ok);
        Assert.True(HangarRules.SetShipDrone(state, state.Drones[0].Id, false).Ok);
        Assert.False(laser.IsTakenIn(first));
        Assert.True(laser.IsTakenIn(second));
        Assert.Equal(HangarError.DroneNotOnShip, HangarRules.SetShipDrone(state, 0, false).Error);
        Assert.True(HangarRules.EquipPet(state, laser.Id).Ok);
        Assert.True(HangarRules.SetShipPet(state, false).Ok);
        Assert.False(laser.IsTakenIn(first));

        // The loss of a ship without them leaves them in the hangar.
        Assert.Null(HangarRules.LossOf(state).Pet);
        HangarRules.LoseShip(state);
        Assert.NotNull(state.Pet);
        Assert.Equal(3, state.Drones.Count);
    }

    [Fact]
    public void A_ship_takes_ten_drones_and_what_is_sold_is_gone_from_every_ship()
    {
        var (state, first, second) = TwoLancers();
        HangarRules.BuyDrone(state, DroneType.Spark, 10);
        HangarRules.BuyDrone(state, DroneType.Sentinel, 2);
        Assert.True(HangarRules.SetShipDrone(state, 0, true, first).Ok);
        Assert.True(HangarRules.SetShipDrone(state, 0, true, second).Ok);
        Assert.Equal(HangarRules.MaxDronesPerShip, state.DronesOf(first).Count());
        Assert.Equal(2, state.DronesOf(first).Count(drone => drone.Type == DroneType.Sentinel)); // the best ones first
        Assert.Equal(HangarError.TooManyOnShip, HangarRules.SetShipDrone(state, 0, true, first).Error);
        HangarRules.SellDrone(state, state.Drones[^1].Id);
        Assert.All(state.Ships.Skip(1), ship => Assert.Equal(9, ship.Drones.Count));
    }

    [Fact]
    public void The_saved_layout_puts_the_drones_and_the_pet_back_with_the_ship()
    {
        var (state, first, _) = TwoLancers();
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.BuyPet(state);
        HangarRules.BuyItem(state, ItemType.Laser2, 2);
        HangarRules.SetShipDrone(state, 0, true, first);
        HangarRules.SetShipPet(state, true, first);
        HangarRules.EquipDrone(state, state.Items[^1].Id, state.Drones[0].Id, first);
        HangarRules.EquipPet(state, state.Items[^2].Id, first);
        HangarRules.SaveLayout(state);
        HangarRules.SetShipDrone(state, 0, false, first);
        HangarRules.SetShipPet(state, false, first);
        Assert.True(HangarRules.RestoreLayout(state).Ok);
        Assert.Single(state.DronesOf(first));
        Assert.True(state.HasPet(first));
        Assert.True(state.Items[^1].IsOnDrone(state.Drones[0].Id, first) && state.Items[^2].IsOnPet(first));
    }

    [Fact]
    public void They_survive_the_database_and_the_wire()
    {
        var (state, first, second) = TwoLancers();
        HangarRules.BuyDrone(state, DroneType.Spark, 2);
        HangarRules.BuyPet(state);
        HangarRules.SetShipDrone(state, state.Drones[1].Id, true, second);
        HangarRules.SetShipPet(state, true, second);
        HangarRules.ActivateShip(state, second);
        var writer = new NetDataWriter();
        state.Serialize(writer);
        var reader = new NetDataReader(writer);
        var sent = HangarState.Read(reader);
        Assert.Equal(0, reader.AvailableBytes);
        var load = HangarJson.Load(HangarJson.Write(state), state.Credits);
        Assert.Empty(load.Losses);
        foreach (var copy in new[] { sent, load.State! })
        {
            Assert.Equal(second, copy.ActiveShip);
            Assert.Equal(state.Ships.Select(ship => (ship.Id, ship.Type, ship.Pet)), copy.Ships.Select(ship => (ship.Id, ship.Type, ship.Pet)));
            Assert.Empty(copy.DronesOf(first));
            Assert.Equal(state.Drones[1].Id, Assert.Single(copy.DronesOf(second)).Id);
        }
        HangarRules.BuyShip(load.State!, ShipType.Lancer);
        Assert.Equal(4, load.State!.Ships.Select(ship => ship.Id).Distinct().Count());
    }

    [Fact]
    public void A_hangar_saved_with_one_ship_of_a_model_keeps_its_drones_and_pet_on_every_ship()
    {
        const string old = """
            {"SchemaVersion":10,"ActiveShip":2,"Ships":[1,2],"NextItemId":9,
             "Items":[{"Id":5,"Type":1,"Fits":[{"Ship":1},{"Ship":2,"Drone":7}]}],
             "Drones":[{"Id":7,"Type":1}],"Pet":{"Modules":[1],"Fitted":[1],"ActiveModule":1,"CollectGroups":1,"Out":false,"Materials":{}},
             "Losses":[{"Id":8,"Ship":3,"Items":[],"Drones":[{"Id":6,"Type":1}],"InsuredCredits":5,"InsuredEter":0}]}
            """;
        var load = HangarJson.Load(old, 100);
        Assert.Empty(load.Losses);
        var state = load.State!;
        Assert.Equal((ShipId)ShipType.Lancer, state.ActiveShip);
        Assert.All(state.Ships, ship => Assert.True(ship.Pet && ship.Drones.SequenceEqual([7])));
        Assert.True(state.Items[0].IsOnDrone(7, ShipType.Lancer));
        Assert.Equal((ShipType.Bastion, 6), (state.Losses[0].Type, state.Losses[0].ShipDrones.Single()));
    }
}
