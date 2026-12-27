using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>Hangars saved before every thing had one place (format 16) get their places when read.</summary>
public class HangarPlacesTests
{
    private const string Old = """
        {"SchemaVersion":16,"ActiveShip":3,"NextItemId":40,
         "Ships":[{"Id":1,"Type":1,"Drones":[],"PetId":0},{"Id":3,"Type":3,"Drones":[20,21],"PetId":30},{"Id":4,"Type":4,"Drones":[20,21,22],"PetId":30}],
         "Items":[{"Id":5,"Type":1,"Fits":[{"Ship":1,"Order":1},{"Ship":3,"Order":1}]},
                  {"Id":6,"Type":1,"Fits":[{"Ship":4,"Order":1}]},
                  {"Id":7,"Type":1,"Fits":[]},
                  {"Id":8,"Type":1,"Fits":[{"Ship":4,"Drone":20},{"Ship":3,"Drone":21}]}],
         "Drones":[{"Id":20,"Type":1},{"Id":21,"Type":1},{"Id":22,"Type":1}],
         "Pets":[{"Id":30,"Fitted":[1],"ActiveModule":1,"CollectGroups":1,"Out":false,"Materials":{"Iron":4}}],
         "PetModules":{"Collect":2},"Materials":{"Iron":70},"Depot":{"Copper":900}}
        """;

    [Fact]
    public void Everything_gets_one_place_and_the_pilot_is_told()
    {
        var load = HangarJson.Load(Old, 100, home: 210);
        Assert.Empty(load.Losses);
        Assert.False(load.Reset);
        var state = load.State!;
        var home = Place.AtStation(210);

        // The ship flown keeps what it shared; the others are parked at the base with what is left to them.
        Assert.Equal([210, 0, 210], state.Ships.Select(ship => ship.Station));
        Assert.True(state.Items[0].IsIn(ShipType.Bastion));
        Assert.True(state.Items[1].IsIn(ShipType.Falcon));
        Assert.Equal(home, state.Items[2].At);
        Assert.True(state.Items[3].IsOnDrone(21, ShipType.Bastion));
        Assert.Equal([20, 21], state.Ships[1].Drones.Order());
        Assert.Equal([22], state.Ships[2].Drones);
        Assert.Equal(30, state.Ships[1].Pet);
        Assert.Equal(0, state.Ships[2].Pet);

        // Goods: the hold's stay in the ship flown, the depot and the spare modules are at the base.
        Assert.Equal(70, state.Materials[MaterialType.Iron]);
        Assert.Equal(4, state.ActivePet!.Materials[MaterialType.Iron]);
        Assert.Equal(900, state.Stations[210].Materials[MaterialType.Copper]);
        Assert.Equal(2, state.Stations[210].PetModules[PetModule.Collect]);
        Assert.NotNull(state.Notice);
        Assert.Equal(210, state.Notice.Station);

        // Saved once (the old one goes to the history), it stays as it is.
        var saved = HangarJson.Write(state);
        Assert.False(HangarJson.SameOwnership(Old, saved));
        var again = HangarJson.Load(saved, 100, home: 101);
        Assert.Empty(again.Losses);
        Assert.Equal(saved, HangarJson.Write(again.State!));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(17)]
    public void Ammunition_goes_into_the_ship_flown_and_the_rest_to_the_station(int version)
    {
        var old = """
            {"SchemaVersion":VERSION,"ActiveShip":2,"NextItemId":9,"SelectedAmmo":3,"SelectedRocket":1,
             "Ships":[{"Id":2,"Type":2,"Drones":[]}],"Items":[{"Id":5,"Type":1,"Fit":{"Ship":2,"Order":1}}],
             "Ammo":{"Standard":400,"Plasma":25000,"Rocket1":70}}
            """.Replace("VERSION", version.ToString()).Replace("\"SelectedAmmo\":3", $"\"SelectedAmmo\":{(int)AmmoType.Plasma}")
            .Replace("\"SelectedRocket\":1", $"\"SelectedRocket\":{(int)AmmoType.Rocket1}");
        var load = HangarJson.Load(old, 100, home: 210);
        Assert.Empty(load.Losses);
        var state = load.State!;
        Assert.Equal(AmmoRules.DefaultRounds, state.AmmoCount(AmmoType.Plasma));
        Assert.Equal(0, state.AmmoCount(AmmoType.Rocket1)); // no launcher
        Assert.Equal(400, state.AmmoCount(AmmoType.Standard)); // what is selected needs a skill: something the pilot can fire too
        Assert.Equal((0, 15_000, 70), (state.Stations[210].Count(AmmoType.Standard), state.Stations[210].Count(AmmoType.Plasma), state.Stations[210].Count(AmmoType.Rocket1)));
        var saved = HangarJson.Write(state);
        Assert.Equal(saved, HangarJson.Write(HangarJson.Load(saved, 100).State!));
        Assert.Null(state.OldAmmo);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(15)]
    public void Parts_blueprints_and_jobs_go_to_the_base_and_the_saved_layout_becomes_a_fitting_for_each_ship(int version)
    {
        var old = $$$"""
            {"SchemaVersion":{{{version}}},"ActiveShip":3,"NextItemId":40,
             "Ships":[{"Id":3,"Type":3,"Drones":[20]},{"Id":2,"Type":2,"Drones":[],"Station":101}],
             "Items":[{"Id":5,"Type":1,"Fit":{"Ship":3,"Order":1}},{"Id":6,"Type":1,"At":{"Kind":1,"Id":101}},{"Id":7,"Type":2,"Fit":{"Ship":3,"Drone":20}}],
             "Drones":[{"Id":20,"Type":1}],
             "Parts":{"HullPlate":12},
             "Blueprints":[{"Id":30,"Product":{"Kind":1,"Type":1},"MaterialLevel":3,"TimeLevel":0},{"Id":31,"Product":{"Kind":1,"Type":2},"RunsLeft":4,"MaterialLevel":0,"TimeLevel":0}],
             "Jobs":[{"Id":32,"Kind":0,"Blueprint":30,"Product":{"Kind":1,"Type":1},"Runs":2,"Count":2,"Parts":{"CableLoom":10},"EndsMs":5,"DurationMs":5}],
             "SavedLayout":[{"Id":7,"Fits":[{"Ship":3,"Drone":20}]},{"Id":5,"Fits":[{"Ship":3,"Order":2}]},{"Id":6,"Fits":[{"Ship":2,"Order":1}]},{"Id":99,"Fits":[{"Ship":3,"Order":1}]}]}
            """;
        var load = HangarJson.Load(old, 100, home: 210);
        Assert.Empty(load.Losses);
        var state = load.State!;
        var home = Place.AtStation(210);
        Assert.Equal(12, state.Stations[210].Count(PartType.HullPlate));
        Assert.Equal([home, home], state.Blueprints.Select(blueprint => blueprint.At));
        Assert.Equal(210, state.Jobs.Single().Station);
        Assert.Equal((210, version >= HangarState.PlacesVersion), (state.Notice!.Station, state.Notice.OnlyIndustry));
        Assert.Null(state.OldParts);
        Assert.Null(state.OldLayout);

        var (bastion, lancer) = (state.Fittings[0], state.Fittings[1]);
        Assert.Equal((ShipType.Bastion, "Kale"), (bastion.Ship, bastion.Name));
        Assert.Equal([ItemType.Laser1], bastion.Weapons);
        Assert.Equal([ItemType.Laser2], Assert.Single(bastion.Drones).Lasers);
        Assert.Equal(ShipType.Lancer, lancer.Ship);
        Assert.Equal([ItemType.Laser1], lancer.Weapons);

        var saved = HangarJson.Write(state);
        Assert.Equal(saved, HangarJson.Write(HangarJson.Load(saved, 100, home: 101).State!));
    }

    [Fact]
    public void A_new_pilot_is_told_nothing()
    {
        Assert.Null(HangarJson.Load(null, 0).State!.Notice);
    }
}
