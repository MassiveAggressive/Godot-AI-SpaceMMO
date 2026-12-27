using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>Every thing is in one place, and is of use only where the pilot is.</summary>
public class StorageRulesTests
{
    private const int OtherBase = 110;

    private static Place HoldOf(HangarState state) => Place.InShip(state.ActiveShip);

    [Fact]
    public void Things_at_another_station_can_be_neither_fitted_sold_dismantled_nor_flown()
    {
        var state = Hangars.Veteran(credits: 100_000_000);
        HangarRules.BuyShip(state, ShipType.Bastion);
        HangarRules.BuyItem(state, ItemType.Laser2);
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.BuyPet(state);
        HangarRules.BuyPetModule(state, PetModule.Collect);
        state.Here().Materials[MaterialType.Iron] = 1000;
        var (laser, drone, pet) = (state.Items[^1], state.Drones[0], state.Pets[0]);

        state.Station = OtherBase;
        Assert.Equal(HangarError.NotHere, HangarRules.Equip(state, laser.Id).Error);
        Assert.Equal(HangarError.NotHere, HangarRules.SellItem(state, laser.Id).Error);
        Assert.Equal(HangarError.NotHere, HangarRules.SellDrone(state, drone.Id).Error);
        Assert.Equal(HangarError.NotHere, HangarRules.ActivateShip(state, ShipType.Bastion).Error);
        Assert.Equal(HangarError.NotHere, HangarRules.Equip(state, laser.Id, ShipType.Bastion).Error);
        Assert.Equal(HangarError.NotOwned, IndustryRules.Dismantle(state, ItemType.Laser2, 1).Error);
        Assert.Equal(HangarError.NotEnoughMaterials, IndustryRules.Refine(state, PartType.HullPlate, 1).Error);
        Assert.Equal(HangarError.NotHere, StorageRules.Move(state, [laser.Id], [], Hangars.Home, HoldOf(state)).Error);
        Assert.Equal(HangarError.NotHere, StorageRules.Move(state, [], [new Goods(GoodsKind.Material, (int)MaterialType.Iron, 5)], Hangars.Home, HoldOf(state)).Error);
        Assert.Equal(HangarError.NotHere, StorageRules.Sell(state, [new Goods(GoodsKind.Material, (int)MaterialType.Iron, 5)], Hangars.Home, false).Error);
        Assert.Equal((Hangars.Home, Hangars.Home, Hangars.Home), (laser.At, drone.At, pet.At));

        // Carried over in the hold, they are of use there.
        state.Station = Hangars.Home.Id;
        Assert.True(StorageRules.Move(state, [laser.Id, drone.Id], [new Goods(GoodsKind.PetModule, (int)PetModule.Collect, 0)], Hangars.Home, HoldOf(state)).Ok);
        Assert.Equal(HoldOf(state), laser.At);
        Assert.Equal(1, state.Hold!.PetModules[PetModule.Collect]);
        state.Station = OtherBase;
        Assert.True(HangarRules.Equip(state, laser.Id).Ok); // right out of the hold
        Assert.True(HangarRules.SellDrone(state, drone.Id).Ok);
    }

    [Fact]
    public void In_space_only_the_ship_and_its_pet_are_in_reach()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000_000);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[0].Id, true);
        HangarRules.BuyItem(state, ItemType.Laser1);
        state.Materials[MaterialType.Iron] = 50;
        state.Station = 0;
        var pet = Place.InPet(state.ActivePet!.Id);
        Assert.True(StorageRules.Move(state, [], [new Goods(GoodsKind.Material, (int)MaterialType.Iron, 20)], HoldOf(state), pet).Ok);
        Assert.Equal((30, 20), (state.MaterialCount(MaterialType.Iron), state.PetMaterialCount(MaterialType.Iron)));
        Assert.Equal(HangarError.NotHere, StorageRules.Move(state, [state.Items[^1].Id], [], Hangars.Home, HoldOf(state)).Error);
        Assert.Equal(HangarError.NotHere, StorageRules.Move(state, [], [new Goods(GoodsKind.Material, (int)MaterialType.Iron, 0)], HoldOf(state), Hangars.Home).Error);
        Assert.Equal(HangarError.NotDocked, StorageRules.Sell(state, [new Goods(GoodsKind.Material, (int)MaterialType.Iron, 1)], HoldOf(state), false).Error);
        Assert.False(HangarRules.BuyItem(state, ItemType.Laser1).Ok);
    }

    [Fact]
    public void A_full_hold_leaves_the_rest_and_a_pet_takes_only_materials()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000_000);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[0].Id, true);
        HangarRules.BuyItem(state, ItemType.Laser1, 2);
        var volume = ItemCatalog.Get(ItemType.Laser1).Volume;
        state.Materials[MaterialType.Iron] = state.CargoRoom - volume - 3;
        state.Here().Materials[MaterialType.Copper] = 100;
        var lasers = state.Items.TakeLast(2).Select(item => item.Id).ToArray();

        Assert.True(StorageRules.Move(state, lasers, [new Goods(GoodsKind.Material, (int)MaterialType.Copper, 0)], Hangars.Home, HoldOf(state)).Ok);
        Assert.Equal([HoldOf(state), Hangars.Home], lasers.Select(id => state.FindItem(id)!.At));
        Assert.Equal((3, 97), (state.MaterialCount(MaterialType.Copper), state.Here().Materials[MaterialType.Copper]));
        Assert.Equal(0, state.CargoRoom);
        Assert.Equal(HangarError.HoldFull, StorageRules.Move(state, [lasers[1]], [], Hangars.Home, HoldOf(state)).Error);
        Assert.Equal(HangarError.OnlyMaterials, StorageRules.Move(state, [lasers[1]], [], Hangars.Home, Place.InPet(state.ActivePet!.Id)).Error);
    }

    [Fact]
    public void Moving_things_is_no_change_of_what_is_owned()
    {
        var state = Hangars.Veteran(credits: 100_000_000);
        HangarRules.BuyItem(state, ItemType.Laser1);
        HangarRules.BuyPetModule(state, PetModule.Collect);
        var before = HangarJson.Write(state);
        StorageRules.Move(state, [state.Items[^1].Id], [new Goods(GoodsKind.PetModule, (int)PetModule.Collect, 1)], Hangars.Home, HoldOf(state));
        Assert.True(HangarJson.SameOwnership(before, HangarJson.Write(state)));
        state.Items.RemoveAt(state.Items.Count - 1);
        Assert.False(HangarJson.SameOwnership(before, HangarJson.Write(state)));
    }

    [Fact]
    public void Worth_counts_every_thing_once_wherever_it_is()
    {
        var state = Hangars.VeteranWithHelpers(credits: 100_000_000);
        HangarRules.BuyItem(state, ItemType.Laser2, 2);
        HangarRules.BuyPet(state);
        HangarRules.BuyDrone(state, DroneType.Spark);
        state.Here().Materials[MaterialType.Iron] = 10;
        var total = Total();
        Assert.Equal(10 * MaterialCatalog.Get(MaterialType.Iron).SellPrice + 2 * ItemCatalog.Get(ItemType.Laser2).Price + PetCatalog.Price
            + DroneCatalog.Get(DroneType.Spark).Price, Worth.In(state, Hangars.Home).Credits);
        HangarRules.SetShipPet(state, state.Pets[0].Id, true);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.EquipPet(state, state.Items[^1].Id);
        StorageRules.Move(state, [state.Items[^2].Id], [Goods.Of(MaterialType.Iron)], Hangars.Home, HoldOf(state));
        Assert.Equal(default, Worth.In(state, Hangars.Home));
        Assert.Equal(total, Total());

        Payment Total() => Worth.In(state, Hangars.Home) + Worth.Sum(state.Ships.Select(ship => Worth.Of(state, ship.Id)));
    }

    /// <summary>Whatever is done in whatever order, nothing appears, vanishes or is in two places, and no hold is over full.</summary>
    [Fact]
    public void Nothing_is_lost_or_doubled_by_any_order_of_moves()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var random = new Random(seed);
            var state = Hangars.Veteran(credits: 100_000_000);
            HangarRules.BuyShip(state, ShipType.Bastion);
            HangarRules.BuyShip(state, ShipType.Falcon);
            HangarRules.BuyItem(state, ItemType.Laser1, 6);
            HangarRules.BuyItem(state, ItemType.RocketLauncher1, 3);
            HangarRules.BuyDrone(state, DroneType.Sentinel, 4);
            HangarRules.BuyPet(state, 2);
            HangarRules.BuyPetModule(state, PetModule.Collect, 3);
            state.Here().Materials[MaterialType.Iron] = 5000;
            state.Here().Ammo[AmmoType.Plasma] = 123_456;
            state.Here().Parts[PartType.HullPlate] = 3_000;
            IndustryRules.BuyBlueprint(state, ItemType.Laser1);
            IndustryRules.AddFoundCopy(state, ItemType.Laser2, 5);
            state.Here().Ammo[AmmoType.Rocket1] = 2_345;
            var expected = Owned(state);
            var ids = state.Items.Select(item => item.Id).Concat(state.Drones.Select(drone => drone.Id)).Concat(state.Pets.Select(pet => pet.Id))
                .Concat(state.Blueprints.Select(blueprint => blueprint.Id)).ToArray();
            for (var step = 0; step < 400; step++)
            {
                var id = ids[random.Next(ids.Length)];
                var ship = state.Ships[random.Next(state.Ships.Count)].Id;
                var what = random.Next(11);
                if (state.Station == 0 && what is >= 2 and <= 6) continue; // the server fits things only at a station
                switch (what)
                {
                    case 0: state.Station = new[] { 0, Hangars.Home.Id, OtherBase }[random.Next(3)]; break;
                    case 1: HangarRules.ActivateShip(state, ship); break;
                    case 2: LoadoutRules.PutOn(state, [id, PlaceIn(state)], LoadoutRules.Anywhere, ship); break;
                    case 3: LoadoutRules.TakeOff(state, [id], ship); break;
                    case 4: HangarRules.UnequipAll(state, ship); break;
                    case 5: if (state.Fittings.Count < 20) state.Keep(ship); break;
                    case 6: if (state.AtBase && state.Fittings.Count > 0) SavedFittingRules.Apply(state, state.Fittings[random.Next(state.Fittings.Count)].Id, ship); break;
                    case 7: HangarRules.SelectAmmo(state, random.Next(2) == 0 ? AmmoType.Standard : AmmoType.Plasma); break;
                    case 8: AmmoRules.SetRefill(state, random.Next(3) == 0 ? 0 : AmmoType.Rocket1, random.Next(3) * 700, ship); break;
                    default:
                        StorageRules.Move(state, [id], [new Goods(GoodsKind.Material, (int)MaterialType.Iron, random.Next(900)),
                            new Goods(GoodsKind.PetModule, (int)PetModule.Collect, random.Next(3)),
                            Goods.Of(AmmoType.Plasma, random.Next(50_000)), Goods.Of(PartType.HullPlate, random.Next(500))], PlaceOf(), PlaceOf());
                        break;
                }
                Assert.Equal(expected, Owned(state));
                Assert.All(state.Ships, one => Assert.True(state.UsedAt(Place.InShip(one.Id)) <= state.CapacityOf(Place.InShip(one.Id))));
                Assert.All(state.Drones, drone => Assert.True(state.Ships.Count(one => one.Drones.Contains(drone.Id)) <= 1));
                Assert.All(state.Pets, pet => Assert.True(state.Ships.Count(one => one.Pet == pet.Id) <= 1));
            }

            // Saved and read again everything is where it was.
            var json = HangarJson.Write(state);
            var load = HangarJson.Load(json, state.Credits);
            Assert.Empty(load.Losses);
            Assert.Null(load.State!.Notice);
            Assert.Equal(json, HangarJson.Write(load.State));

            Place PlaceOf() => random.Next(4) switch
            {
                0 => Place.InShip(state.Ships[random.Next(state.Ships.Count)].Id),
                1 => Place.InPet(state.Pets[random.Next(state.Pets.Count)].Id),
                2 => Place.AtStation(OtherBase),
                _ => Hangars.Home,
            };

            int PlaceIn(HangarState owner) => random.Next(2) == 0 ? LoadoutRules.ModuleKey(PetModule.Collect) : owner.Items[0].Id;
        }
    }

    private static (int Items, int Drones, int Pets, int Iron, int Modules, long Plasma, long Rockets, int Plates, int Blueprints) Owned(HangarState state)
    {
        var stores = state.Stations.Values.Concat(state.Ships.Select(ship => ship.Hold)).ToList();
        return (state.Items.Select(item => item.Id).Distinct().Count(), state.Drones.Count, state.Pets.Count,
            stores.Sum(store => store.Materials.GetValueOrDefault(MaterialType.Iron)) + state.Pets.Sum(pet => pet.Materials.GetValueOrDefault(MaterialType.Iron)),
            stores.Sum(store => store.PetModules.GetValueOrDefault(PetModule.Collect)) + state.Pets.Sum(pet => pet.Fitted.Count),
            stores.Sum(store => (long)store.Count(AmmoType.Plasma)), stores.Sum(store => (long)store.Count(AmmoType.Rocket1)),
            stores.Sum(store => store.Count(PartType.HullPlate)), state.Blueprints.Select(blueprint => blueprint.Id).Distinct().Count());
    }
}
