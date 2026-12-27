using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>Several ships of a model, and drones and the pet put with each ship.</summary>
public class OwnedShipTests
{
    /// <summary>A veteran with two Bastions; returns their ids.</summary>
    private static (HangarState State, ShipId First, ShipId Second) TwoBastions()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        Assert.True(HangarRules.BuyShip(state, ShipType.Bastion).Ok);
        Assert.True(HangarRules.BuyShip(state, ShipType.Bastion).Ok);
        return (state, state.Ships[1].Id, state.Ships[2].Id);
    }

    [Fact]
    public void Ships_of_a_model_are_told_apart_with_layouts_of_their_own()
    {
        var (state, first, second) = TwoBastions();
        Assert.Equal((ShipId)ShipType.Bastion, first);
        Assert.NotEqual(first, second);
        Assert.Equal(["Kale", "Kale 2"], [state.ShipName(first), state.ShipName(second)]);
        HangarRules.BuyItem(state, ItemType.Laser2);
        var laser = state.Items[^1];
        Assert.True(HangarRules.Equip(state, laser.Id, second).Ok);
        Assert.Empty(state.ItemsOn(first));
        Assert.True(HangarRules.ActivateShip(state, second).LoadoutChanged);
        Assert.Equal(ShipType.Bastion, state.ActiveType);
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
        var (state, first, second) = TwoBastions();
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
        Assert.False(HangarRules.SetShipDrone(state, 0, true, second).LoadoutChanged); // all that are left, on a ship not flown
        Assert.Equal(HangarError.AlreadyEquipped, HangarRules.SetShipDrone(state, state.Drones[0].Id, true).Error);
        Assert.Equal(HangarError.OnOtherShip, HangarRules.SetShipDrone(state, state.Drones[1].Id, true).Error);
        Assert.Equal([1, 2], [state.DronesOf(first).Count(), state.DronesOf(second).Count()]);
        Assert.Single(state.FlyingDrones);
        Assert.True(HangarRules.SetShipPet(state, state.Pets[^1].Id, true).Ok);
        Assert.True(state.CanUsePet);
        Assert.Null(state.PetOf(second));

        // Off the ship its items come back to the station; until then they are on no other ship.
        Assert.True(HangarRules.EquipDrone(state, laser.Id, state.Drones[0].Id, first).Ok);
        Assert.Equal(HangarError.OnOtherShip, HangarRules.EquipDrone(state, laser.Id, state.Drones[1].Id, second).Error);
        Assert.True(HangarRules.SetShipDrone(state, state.Drones[0].Id, false).Ok);
        Assert.Equal(Hangars.Home, laser.At);
        Assert.Equal(HangarError.DroneNotOnShip, HangarRules.SetShipDrone(state, 0, false).Error);
        Assert.True(HangarRules.EquipPet(state, laser.Id).Ok);
        Assert.True(HangarRules.SetShipPet(state, 0, false).Ok);
        Assert.False(laser.IsTakenIn(first));

        // The loss of a ship without them leaves them in the hangar.
        Assert.Null(HangarRules.LossOf(state).Pet);
        HangarRules.LoseShip(state);
        Assert.Single(state.Pets);
        Assert.Equal(3, state.Drones.Count);
    }

    [Fact]
    public void A_ship_takes_ten_drones_and_what_is_sold_is_gone_from_it()
    {
        var (state, first, second) = TwoBastions();
        HangarRules.BuyDrone(state, DroneType.Spark, 10);
        HangarRules.BuyDrone(state, DroneType.Sentinel, 2);
        Assert.True(HangarRules.SetShipDrone(state, 0, true, first).Ok);
        Assert.True(HangarRules.SetShipDrone(state, 0, true, second).Ok); // the two left
        Assert.Equal(HangarRules.MaxDronesPerShip, state.DronesOf(first).Count());
        Assert.Equal(2, state.DronesOf(first).Count(drone => drone.Type == DroneType.Sentinel)); // the best ones first
        Assert.Equal(HangarError.TooManyOnShip, HangarRules.SetShipDrone(state, 0, true, first).Error);
        HangarRules.SellDrone(state, state.Drones[^1].Id);
        Assert.Equal([9, 2], state.Ships.Skip(1).Select(ship => ship.Drones.Count));
    }

    [Fact]
    public void A_saved_fitting_puts_the_drones_and_the_pet_back_with_the_ship()
    {
        var (state, first, _) = TwoBastions();
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.BuyPet(state);
        HangarRules.BuyItem(state, ItemType.Laser2, 2);
        HangarRules.SetShipDrone(state, 0, true, first);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true, first);
        HangarRules.EquipDrone(state, state.Items[^1].Id, state.Drones[0].Id, first);
        HangarRules.EquipPet(state, state.Items[^2].Id, first);
        var kept = state.Keep(first);
        HangarRules.SetShipDrone(state, 0, false, first);
        HangarRules.SetShipPet(state, 0, false, first);
        Assert.True(SavedFittingRules.Apply(state, kept, first).Ok);
        Assert.Single(state.DronesOf(first));
        Assert.NotNull(state.PetOf(first));
        Assert.Single(state.ItemsOnDrone(state.Drones[0].Id, first));
        Assert.Single(state.ItemsOnPet(first));
    }

    [Fact]
    public void They_survive_the_database_and_the_wire()
    {
        var (state, first, second) = TwoBastions();
        HangarRules.BuyDrone(state, DroneType.Spark, 2);
        HangarRules.BuyPet(state);
        HangarRules.SetShipDrone(state, state.Drones[1].Id, true, second);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true, second);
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
        load.State!.Station = state.Station;
        HangarRules.BuyShip(load.State!, ShipType.Bastion);
        Assert.Equal(4, load.State!.Ships.Select(ship => ship.Id).Distinct().Count());
    }

    [Fact]
    public void A_hangar_saved_with_one_ship_of_a_model_keeps_its_drones_and_pet_on_a_ship_that_takes_them()
    {
        const string old = """
            {"SchemaVersion":10,"ActiveShip":3,"Ships":[2,3],"NextItemId":9,"AutoRockets":false,
             "Items":[{"Id":5,"Type":1,"Fits":[{"Ship":2,"Drone":7},{"Ship":3,"Drone":7}]}],
             "Drones":[{"Id":7,"Type":1}],"Pet":{"Modules":[1],"Fitted":[1],"ActiveModule":1,"CollectGroups":1,"Out":false,"Materials":{}},
             "Losses":[{"Id":8,"Ship":3,"Items":[],"Drones":[{"Id":6,"Type":1}],"InsuredCredits":5,"InsuredEter":0}]}
            """;
        var load = HangarJson.Load(old, 100);
        Assert.Empty(load.Losses);
        var state = load.State!;
        Assert.Equal((ShipId)ShipType.Bastion, state.ActiveShip);
        Assert.Equal([7], state.Ships[1].Drones);
        Assert.True(state.ActivePet is { Id: > 8, ActiveModule: PetModule.Defense });
        Assert.True(state.Items[0].IsOnDrone(7, ShipType.Bastion));
        // The Lancer takes neither (any more): what it had on them is free for it again.
        Assert.Empty(state.Ships[0].Drones);
        Assert.Null(state.PetOf(ShipType.Lancer));
        Assert.False(state.Items[0].IsTakenIn(ShipType.Lancer));
        Assert.Equal((ShipType.Bastion, 6), (state.Losses[0].Type, state.Losses[0].ShipDrones.Single()));
    }

    [Fact]
    public void The_only_pet_of_an_older_hangar_becomes_the_first_of_the_pets()
    {
        const string old = """
            {"SchemaVersion":15,"ActiveShip":3,"Ships":[{"Id":3,"Type":3,"Drones":[],"Pet":true},{"Id":4,"Type":4,"Drones":[],"Pet":false}],"NextItemId":9,
             "Items":[{"Id":5,"Type":1,"Fits":[{"Ship":3,"Pet":true}]}],
             "Pet":{"Modules":[1,2],"Fitted":[1],"ActiveModule":1,"CollectGroups":1,"Out":true,"Materials":{"Iron":4}},
             "Losses":[{"Id":8,"Ship":5,"Type":5,"ShipDrones":[],"Items":[],"Drones":[],"Pet":{"Modules":[1,3],"Fitted":[3]},"InsuredCredits":5,"InsuredEter":0}]}
            """;
        var load = HangarJson.Load(old, 100);
        Assert.Empty(load.Losses);
        var state = load.State!;
        state.Station = HangarState.DefaultHome;
        var pet = Assert.Single(state.Pets);
        Assert.Same(pet, state.ActivePet);
        Assert.Null(state.PetOf(ShipType.Falcon));
        Assert.True(pet.Out);
        Assert.Equal([PetModule.Defense], pet.Fitted);
        Assert.Equal(1, state.Here().PetModules[PetModule.Collect]); // bought, but in no slot
        Assert.Equal(4, state.PetMaterialsHeld);
        Assert.True(state.Items[0].IsOnPet(ShipType.Bastion));
        var lost = state.Losses[0].Pet!;
        Assert.Equal([PetModule.Defense, PetModule.Kamikaze], lost.Fitted); // all of it was lost, and is bought again
        Assert.True(lost.Id > 0 && lost.Id != pet.Id && state.NextItemId > Math.Max(pet.Id, lost.Id));

        // Saved again it is as it is, and the first such save counts as a change (the old one goes to the history).
        var saved = HangarJson.Write(state);
        Assert.DoesNotContain("\"Pet\":{\"", saved.Split("\"Losses\"")[0]);
        Assert.False(HangarJson.SameOwnership(old, saved));
        var again = HangarJson.Load(saved, 100);
        Assert.Empty(again.Losses);
        Assert.Equal(pet.Id, Assert.Single(again.State!.Pets).Id);
        Assert.True(HangarJson.SameOwnership(saved, HangarJson.Write(again.State!)));
    }

    [Fact]
    public void Weak_ships_take_neither_drones_nor_a_pet()
    {
        var state = Hangars.Veteran(credits: 100_000_000);
        HangarRules.BuyDrone(state, DroneType.Spark, 2);
        HangarRules.BuyPet(state);
        var weak = new[] { ShipType.Starter, ShipType.Lancer, ShipType.Mole };
        foreach (var type in ShipCatalog.PlayerShips)
        {
            if (type != ShipType.Starter) Assert.True(HangarRules.BuyShip(state, type).Ok);
            var takes = !weak.Contains(type);
            Assert.Equal(takes, ShipCatalog.Get(type).CarriesHelpers);
            var expected = takes ? HangarError.None : HangarError.ShipTooWeak;
            Assert.Equal(expected, HangarRules.SetShipDrone(state, 0, true, type).Error);
            Assert.Equal(takes ? HangarError.AlreadyEquipped : HangarError.ShipTooWeak, HangarRules.SetShipDrone(state, state.Drones[0].Id, true, type).Error);
            Assert.Equal(expected, HangarRules.SetShipPet(state, state.Pets[0].Id, true, type).Error);
            Assert.Equal(takes ? 2 : 0, state.DronesOf(type).Count());
            if (takes) HangarRules.SetShipDrone(state, 0, false, type); // for the next ship
            if (takes) HangarRules.SetShipPet(state, 0, false, type);
        }

        // Nor does a fitting, or the loss of such a ship, put them back.
        HangarRules.BuyItem(state, ItemType.Laser1, 2);
        var (onDrone, onPet) = (state.Items[^1], state.Items[^2]);
        onDrone.FitTo(ShipType.Lancer, state.Drones[0].Id);
        onPet.FitTo(ShipType.Lancer, pet: true);
        var fitting = SavedFittingRules.Of(state, ShipType.Lancer);
        (fitting.Name, fitting.Pet) = ("Mızrak", true);
        Assert.Equal(HangarError.NoFreeSlot, SavedFittingRules.Save(state, fitting).Error);
        HangarRules.UnequipAll(state, ShipType.Lancer);
        Assert.False(onDrone.IsTakenIn(ShipType.Lancer) || onPet.IsTakenIn(ShipType.Lancer));
        Assert.Empty(state.DronesOf(ShipType.Lancer));
        state.Losses.Add(new ShipLoss
        {
            Id = 5000, Ship = new ShipId(4000), Type = ShipType.Lancer, ShipDrones = [6000],
            Drones = [new OwnedDrone { Id = 6000, Type = DroneType.Spark, At = Hangars.Home }], Pet = new OwnedPet { Id = 6001 },
        });
        Assert.True(HangarRules.Rebuy(state, 5000).Ok);
        Assert.Equal((3, 2), (state.Drones.Count, state.Pets.Count));
        Assert.Empty(state.FlyingDrones);
        Assert.Null(state.ActivePet);
    }
}
