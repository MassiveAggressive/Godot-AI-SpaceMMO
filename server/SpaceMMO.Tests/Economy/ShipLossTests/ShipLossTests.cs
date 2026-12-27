using LiteNetLib.Utils;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;
using SpaceMMO.ZoneServer;
using Xunit.Abstractions;

namespace SpaceMMO.Tests;

public class ShipLossTests(ITestOutputHelper output)
{
    /// <summary>A Bastion flown with 2 LZ-2, a drone with one and a pet with one; the starter has its LZ-1s, one LZ-3 is spare.</summary>
    private static HangarState Fleet()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Bastion);
        HangarRules.ActivateShip(state, ShipType.Bastion);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        HangarRules.BuyPetModule(state, PetModule.Defense, 2);
        HangarRules.FitPetModule(state, PetModule.Defense, true); // the other one stays in the hangar
        HangarRules.BuyItem(state, ItemType.Laser2, 4);
        HangarRules.BuyItem(state, ItemType.Laser3);
        var lasers = state.Items.Where(item => item.Type == ItemType.Laser2).ToList();
        HangarRules.Equip(state, lasers[0].Id);
        HangarRules.Equip(state, lasers[1].Id);
        HangarRules.EquipDrone(state, lasers[2].Id, state.Drones[0].Id);
        HangarRules.EquipPet(state, lasers[3].Id);
        state.Materials[MaterialType.Aegit] = 50;
        state.ActivePet!.Materials[MaterialType.Aegit] = 20;
        return state;
    }

    private const long FleetValue = 50_000 + 75_000 + 50_000 + 20_000 + 4 * 9_000;

    [Fact]
    public void The_ship_goes_with_everything_on_it_and_the_hangar_is_safe()
    {
        var state = Fleet();
        var credits = state.Credits;

        var result = HangarRules.LoseShip(state);

        Assert.Equal("death:Bastion,Laser2x4,Sentinelx1,pet", result.Reference);
        Assert.Equal([ShipType.Starter], state.Ships.Select(owned => owned.Type));
        Assert.Equal(ShipType.Starter, state.ActiveShip);
        Assert.Equal([ItemType.Laser1, ItemType.Laser1, ItemType.Laser3], state.Items.Select(item => item.Type));
        Assert.Empty(state.Drones);
        Assert.Empty(state.Pets);
        Assert.Equal(1, state.Here().PetModules[PetModule.Defense]);
        Assert.Empty(state.Materials);

        const long insured = 50_000 * 8 / 10; // the Bastion alone, not what was on it
        Assert.Equal(credits + insured, state.Credits);
        Assert.Equal(-insured, result.Spent.Credits);
        Assert.Equal(insured, Assert.Single(state.Losses).InsuredCredits);
    }

    [Fact]
    public void A_loss_is_bought_again_in_one_go_with_everything_in_its_place()
    {
        var state = Fleet();
        var before = state.ActiveItems.Select(item => item.Id).ToList();
        HangarRules.LoseShip(state);
        var loss = state.Losses[0];
        Assert.Equal(new Payment(Credits: FleetValue), HangarRules.RebuyPrice(loss));

        state.Credits = FleetValue - 1;
        Assert.Equal(HangarError.NotEnoughCredits, HangarRules.Rebuy(state, loss.Id).Error);
        Assert.Single(state.Losses);
        state.Credits = FleetValue;
        Assert.True(HangarRules.Rebuy(state, loss.Id).Ok);

        Assert.Equal(0, state.Credits);
        Assert.Equal(ShipType.Bastion, state.ActiveShip);
        Assert.Equal(before.Order(), state.ActiveItems.Select(item => item.Id).Order());
        Assert.Single(state.ItemsOnPet(ShipType.Bastion));
        Assert.Equal([PetModule.Defense], state.ActivePet!.Fitted);
        Assert.Empty(state.Losses);
        Assert.Equal(state.Items.Count, state.Items.Select(item => item.Id).Distinct().Count());
        Assert.Equal(HangarError.NotOwned, HangarRules.Rebuy(state, loss.Id).Error);
    }

    [Fact]
    public void What_was_bought_meanwhile_stays_beside_what_comes_back()
    {
        var state = Fleet();
        HangarRules.LoseShip(state);
        HangarRules.BuyShip(state, ShipType.Bastion);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        for (var i = 0; i < 10; i++) HangarRules.BuyDrone(state, DroneType.Spark);
        Assert.Equal(new Payment(Credits: FleetValue), HangarRules.RebuyPrice(state.Losses[0]));
        Assert.True(HangarRules.Rebuy(state, state.Losses[0].Id).Ok);
        Assert.Equal(2, state.CountShips(ShipType.Bastion)); // the one bought meanwhile stays, the lost one comes back as itself
        Assert.Equal(ShipType.Bastion, state.ActiveShip);
        Assert.Equal(11, state.Drones.Count);
        Assert.Equal(2, state.Pets.Count);
        Assert.NotSame(state.ActivePet, state.PetOf(state.Ships[1].Id));
        Assert.Equal([PetModule.Defense], state.ActivePet!.Fitted);
        Assert.Equal(DroneType.Sentinel, Assert.Single(state.FlyingDrones).Type); // not the drones bought for another ship
        Assert.Equal(4, state.Items.Count(item => item.Type == ItemType.Laser2 && item.IsTakenIn(ShipType.Bastion)));
    }

    [Fact]
    public void The_free_starter_kit_is_given_again_but_never_paid()
    {
        var state = HangarState.CreateStarter(credits: 100);
        for (var i = 0; i < 5; i++) Assert.True(HangarRules.LoseShip(state).Spent.IsNone);
        Assert.Equal(100, state.Credits);
        Assert.Empty(state.Losses);
        Assert.Equal([ShipType.Starter], state.Ships.Select(owned => owned.Type));
        Assert.Equal(HangarState.StarterLasers, state.ActiveItems.Count());
        Assert.All(state.Items, item => Assert.True(item.Free));
    }

    [Fact]
    public void What_is_given_for_free_is_never_sold_taken_apart_or_left_in_a_wreck()
    {
        var state = HangarState.CreateStarter(credits: 100);
        HangarRules.UnequipAll(state);
        Assert.Equal(HangarError.FreeItem, HangarRules.SellItem(state, state.Items[0].Id).Error);
        Assert.Equal(HangarError.NotOwned, IndustryRules.Dismantle(state, ItemType.Laser1, 1).Error);
        Assert.Equal(0, Worth.In(state, Hangars.Home).Credits);
        state = HangarJson.Load(HangarJson.Write(state), 100).State!;
        Assert.All(state.Items, item => Assert.True(item.Free));
        state.Station = Hangars.Home.Id;
        foreach (var item in state.Items.ToList()) HangarRules.Equip(state, item.Id);
        state.Hold.Ammo.Clear();
        for (var seed = 0; seed < 20; seed++) Assert.True(Wreckage.Of(state, new Random(seed)).IsEmpty);
    }

    [Fact]
    public void A_starter_is_taken_for_free_where_there_is_none_and_the_ship_left_stays()
    {
        var state = Fleet();
        state.Station = 0;
        Assert.Equal(HangarError.NotDocked, HangarRules.TakeStarter(state).Error);
        state.Station = 110;
        var credits = state.Credits;
        Assert.True(HangarRules.TakeStarter(state).Ok);
        Assert.Equal(ShipType.Starter, state.ActiveType);
        Assert.Equal(110, state.FindShip(ShipType.Bastion)!.Station);
        Assert.Equal(HangarState.StarterLasers, state.ActiveItems.Count(item => item.Free));
        Assert.Equal(HangarState.StarterAmmo, state.AmmoCount(AmmoType.Standard)); // what the Bastion had
        Assert.Equal(credits, state.Credits);
        Assert.Equal(2, state.CountShips(ShipType.Starter)); // the one at the other base is still there

        // Back and forth between the two gives nothing more.
        for (var i = 0; i < 3; i++)
        {
            HangarRules.ActivateShip(state, ShipType.Bastion);
            Assert.True(HangarRules.TakeStarter(state).Ok);
        }
        Assert.Equal(2, state.CountShips(ShipType.Starter));
        Assert.Equal(HangarState.StarterLasers, state.Items.Count(item => item.Free));
        Assert.Equal(HangarState.StarterAmmo, state.AmmoCount(AmmoType.Standard));
    }

    [Fact]
    public void Half_of_what_was_on_the_ship_is_left_on_average_and_the_taker_gets_it_as_far_as_it_fits()
    {
        var state = Fleet();
        const int tries = 2000;
        var (lasers, pets, iron) = (0, 0, 0);
        for (var seed = 0; seed < tries; seed++)
        {
            var one = Wreckage.Of(state, new Random(seed));
            lasers += one.Items.Count;
            pets += one.Pets;
            iron += one.Goods.Count(MaterialType.Aegit) >= 50 ? 1 : 0;
            Assert.DoesNotContain(ItemType.Laser3, one.Items); // that one is at the station
        }
        Assert.InRange(lasers / (double)tries, 1.9, 2.1); // of 4
        Assert.InRange(pets / (double)tries, 0.45, 0.55);
        Assert.InRange(iron / (double)tries, 0.45, 0.55);

        var left = new Wreckage { Items = [ItemType.Laser1, ItemType.Laser5], Drones = [DroneType.Guardian] };
        left.Goods.Add(AmmoType.Plasma, 5_500);
        left.Goods.Add(MaterialType.Iron, 5_000);
        var taker = Hangars.Veteran();
        taker.Hold.Ammo.Clear();
        var before = taker.Items.Count;
        var taken = left.TakeInto(taker);
        Assert.Equal(0, taker.CargoRoom);
        Assert.Equal(before + 2, taker.Items.Count);
        Assert.All(taker.Items.Skip(before), item => Assert.True(item.At.IsIn(taker.ActiveShip) && !item.Free));
        Assert.Single(taker.Drones);
        Assert.Equal(5_500, taker.AmmoCount(AmmoType.Plasma));
        Assert.Equal(5_000, left.Goods.Count(MaterialType.Iron) + taker.MaterialCount(MaterialType.Iron));
        Assert.Contains("Laser5x1", taken);
        Assert.False(left.IsEmpty);
        Assert.Equal("", left.TakeInto(taker)); // full
        taker.Materials.Clear();
        left.TakeInto(taker);
        Assert.Equal(taker.Items.Count, taker.Items.Select(item => item.Id).Distinct().Count());
    }

    [Fact]
    public void Blueprints_in_the_hold_are_lost_with_the_ship_and_may_be_in_the_wreck()
    {
        var state = Hangars.Veteran();
        var hold = Place.InShip(state.ActiveShip);
        state.Blueprints.Add(new OwnedBlueprint { Id = 800, Product = ItemType.Laser3, MaterialLevel = 7, At = hold });
        state.Blueprints.Add(new OwnedBlueprint { Id = 801, Product = ItemType.Laser3, At = Hangars.Home });
        state.Blueprints.Add(new OwnedBlueprint { Id = 802, Product = ItemType.Laser5, RunsLeft = 6, TimeLevel = 2, At = hold });
        state.Hold.Add(PartType.HullPlate, 40);
        var left = Enumerable.Range(0, 100).Select(seed => Wreckage.Of(state, new Random(seed)))
            .First(one => one.Blueprints.Count == 2 && one.Goods.Count(PartType.HullPlate) == 40);
        left.Items.Clear();
        left.Goods.Ammo.Clear();
        HangarRules.LoseShip(state);
        Assert.Equal([801], state.Blueprints.Select(blueprint => blueprint.Id));

        var taker = Hangars.Veteran();
        for (var i = 0; i < ResearchCatalog.MaxCopies; i++) taker.Blueprints.Add(new OwnedBlueprint { Id = 900 + i, Product = ItemType.Laser1, RunsLeft = 1, At = Hangars.Home });
        taker.NextItemId = 2000;
        var room = taker.CargoRoom;
        Assert.Contains("blueprint:item:Laser3", left.TakeInto(taker));
        var original = taker.Blueprints[^1];
        Assert.Equal((2000, (int?)null, 7, Place.InShip(taker.ActiveShip)), (original.Id, original.RunsLeft, original.MaterialLevel, original.At));
        Assert.Equal(40, taker.Hold.Count(PartType.HullPlate));
        Assert.Equal(room - 41, taker.CargoRoom);
        Assert.Equal(6, Assert.Single(left.Blueprints).RunsLeft); // as many copies as a pilot may have
        taker.Blueprints.RemoveAll(blueprint => blueprint.IsCopy);
        Assert.Equal("copy:item:Laser5:6x1", left.TakeInto(taker));
        Assert.True(left.IsEmpty);
    }

    [Fact]
    public void The_strongest_armed_ship_left_flies_next_and_a_starter_only_when_none_is_armed()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.BuyShip(state, ShipType.Titan); // unarmed
        HangarRules.BuyItem(state, ItemType.Laser2);
        HangarRules.Equip(state, state.Items[^1].Id, ShipType.Lancer);
        HangarRules.LoseShip(state);
        Assert.Equal(ShipType.Lancer, state.ActiveShip);
        Assert.False(state.Owns(ShipType.Starter));
        HangarRules.LoseShip(state); // only the unarmed Titan is left
        Assert.Equal(ShipType.Starter, state.ActiveType);
        Assert.Equal(HangarState.StarterLasers, state.ActiveItems.Count());
        Assert.True(state.Owns(ShipType.Titan));
    }

    [Fact]
    public void Only_the_last_losses_are_kept_and_they_survive_the_database_and_the_wire()
    {
        var state = Fleet();
        for (var i = 0; i < 4; i++)
        {
            HangarRules.LoseShip(state);
            HangarRules.BuyShip(state, ShipType.Bastion);
            HangarRules.ActivateShip(state, state.Ships[^1].Id);
        }
        Assert.Equal(HangarState.MaxLosses, state.Losses.Count);
        Assert.True(state.Losses[0].Id < state.Losses[1].Id);

        state = Fleet();
        HangarRules.LoseShip(state);
        var writer = new NetDataWriter();
        state.Serialize(writer);
        var reader = new NetDataReader(writer);
        var sent = HangarState.Read(reader);
        Assert.Equal(0, reader.AvailableBytes);
        var load = HangarJson.Load(HangarJson.Write(state), state.Credits);
        Assert.Empty(load.Losses);
        foreach (var copy in new[] { sent, load.State! })
        {
            copy.Station = state.Station;
            Assert.Equal(state.Losses[0].InsuredCredits, copy.Losses[0].InsuredCredits);
            Assert.True(HangarRules.Rebuy(copy, state.Losses[0].Id).Ok);
            Assert.Equal(4, copy.Items.Count(item => item.Type == ItemType.Laser2 && item.IsTakenIn(ShipType.Bastion)));
        }
    }

    /// <summary>
    /// The balance: what is to be earned again takes minutes, not hours, hunting what such a ship hunts (15 s between kills, plain
    /// ammunition's multiplier given, no skill bonuses): at most a quarter of an hour for a pilot who gets back to the wreck (half of
    /// what was on the ship), at most half an hour for one who does not.
    /// </summary>
    [Theory]
    [InlineData(ShipType.Lancer, ItemType.Laser2, 2, DroneType.Spark, 1, ShipType.Hermes)]
    [InlineData(ShipType.Bastion, ItemType.Laser3, 3, DroneType.Spark, 2, ShipType.Atalanta)]
    [InlineData(ShipType.Falcon, ItemType.Laser5, 4, DroneType.Sentinel, 2, ShipType.Attila)]
    [InlineData(ShipType.Titan, ItemType.Laser6, 6, DroneType.Sentinel, 3, ShipType.Fenrir)]
    [InlineData(ShipType.Admiral, ItemType.Laser4, 10, DroneType.Guardian, 3, ShipType.Ymir)]
    public void Earning_a_lost_ship_again_takes_minutes(ShipType ship, ItemType laser, int drones, DroneType drone, int ammo, ShipType prey)
    {
        var lasers = ShipCatalog.Get(ship).WeaponSlots + drones * DroneCatalog.Get(drone).Slots;
        var loss = new ShipLoss
        {
            Ship = ship,
            Type = ship,
            Items = Enumerable.Range(0, lasers).Select(i => new OwnedItem { Id = i + 1, Type = laser, At = Hangars.Home }).ToList(),
            Drones = Enumerable.Range(0, drones).Select(i => new OwnedDrone { Id = 100 + i, Type = drone, At = Hangars.Home }).ToList(),
            Pet = ship == ShipType.Lancer ? null : new OwnedPet { Fitted = [PetModule.Defense] },
        };
        var hull = ShipCatalog.Get(ship).Price;
        var all = HangarRules.RebuyPrice(loss);
        var paid = Insurance.For(ship);
        var (item, npc) = (ItemCatalog.Get(laser), ShipCatalog.Get(prey));
        var damage = lasers * (item.DamageMin + item.DamageMax) / 2.0 * ammo * 0.85;
        var killMinutes = ((npc.MaxHull + npc.MaxShield) / damage + 15) / 60;
        double Minutes(double lostShare) => killMinutes * Math.Max((hull - paid + (all.Credits - hull) * lostShare) / npc.CreditReward,
            all.Eter * lostShare / Math.Max(1, npc.EterReward));
        var (withWreck, without) = (Minutes(1 - Wreckage.KeptShare), Minutes(1));
        output.WriteLine($"{ship}: worth {all.Credits:N0} + {all.Eter:N0} Eter, insured {paid:N0}, {withWreck:0.0} min with the wreck, {without:0.0} without");
        Assert.InRange(withWreck, 1, 15);
        Assert.InRange(without, 1, 30);
    }
}
