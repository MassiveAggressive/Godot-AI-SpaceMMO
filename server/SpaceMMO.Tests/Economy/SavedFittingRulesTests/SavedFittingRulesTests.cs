using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class SavedFittingRulesTests
{
    /// <summary>A Bastion with three lasers, a drone with one and a pet with one and a module; its fitting kept.</summary>
    private static (HangarState State, int Fitting) Equipped(long credits = 100_000_000)
    {
        var state = Hangars.VeteranWithHelpers(credits);
        HangarRules.BuyItem(state, ItemType.Laser3, 3);
        HangarRules.BuyDrone(state, DroneType.Sentinel);
        HangarRules.BuyPet(state);
        HangarRules.BuyPetModule(state, PetModule.Collect);
        Assert.True(LoadoutRules.PutOn(state, [state.Drones[0].Id, state.Pets[0].Id, LoadoutRules.ModuleKey(PetModule.Collect)]).Ok);
        Assert.True(HangarRules.Equip(state, state.Items[^3].Id).Ok);
        Assert.True(HangarRules.EquipDrone(state, state.Items[^2].Id, state.Drones[0].Id).Ok);
        Assert.True(HangarRules.EquipPet(state, state.Items[^1].Id).Ok);
        return (state, state.Keep());
    }

    private static string Text(SavedFitting fitting) =>
        $"{fitting.Ship}: {string.Join(',', fitting.Weapons)} | {string.Join(';', fitting.Drones.Select(drone => $"{drone.Type}({string.Join(',', drone.Lasers)})"))}"
        + $" | {fitting.Pet} {string.Join(',', fitting.PetLasers)} {string.Join(',', fitting.Modules)}";

    [Fact]
    public void A_fitting_puts_the_ship_back_as_it_was()
    {
        var (state, id) = Equipped();
        var before = Text(state.Fittings[0]);
        Assert.Equal("Bastion: Laser1,Laser1,Laser3 | Sentinel(Laser3) | True Laser3 Collect", before);
        HangarRules.UnequipAll(state);
        HangarRules.SetShipDrone(state, 0, false);
        HangarRules.SetShipPet(state, 0, false);
        HangarRules.BuyItem(state, ItemType.Laser2);
        HangarRules.Equip(state, state.Items[^1].Id); // not in it: comes off
        Assert.Empty(SavedFittingRules.Missing(state, state.Fittings[0], state.ActiveShip));
        Assert.True(SavedFittingRules.Apply(state, id).LoadoutChanged);
        Assert.Equal(before, Text(SavedFittingRules.Of(state, state.ActiveShip)));
        Assert.Equal(Hangars.Home, state.Items[^1].At);
        Assert.Equal(HangarError.NothingMissing, SavedFittingRules.BuyMissing(state, id).Error);
    }

    [Fact]
    public void It_goes_on_any_ship_of_the_model_and_what_is_missing_is_bought()
    {
        var (state, id) = Equipped();
        HangarRules.BuyShip(state, ShipType.Bastion);
        var second = state.Ships[^1].Id;
        HangarRules.BuyItem(state, ItemType.Laser1);
        var missing = SavedFittingRules.Missing(state, state.Fittings[0], second);
        Assert.Equal("Laser1x1,Laser3x3,Sentinelx1,petx1,Collectx1", string.Join(',', missing)); // the other ship's things stay on it
        Assert.True(SavedFittingRules.Apply(state, id, second).Ok); // what there is
        Assert.Single(state.ItemsOn(second));

        var (credits, things) = (state.Credits, state.Items.Count);
        var price = missing.Sum(part => part.Price.Credits);
        state.Credits = price - 1;
        Assert.Equal(HangarError.NotEnoughCredits, SavedFittingRules.BuyMissing(state, id, second).Error);
        Assert.Equal((price - 1, things), (state.Credits, state.Items.Count));
        state.Credits = credits;
        var bought = SavedFittingRules.BuyMissing(state, id, second);
        Assert.Equal((HangarError.None, price, "fitting:Laser1x1,Laser3x3,Sentinelx1,petx1,Collectx1"), (bought.Error, bought.Spent.Credits, bought.Reference));
        Assert.Equal(credits - price, state.Credits);
        Assert.Equal(Text(state.Fittings[0]), Text(SavedFittingRules.Of(state, second)));
        Assert.Equal(Text(state.Fittings[0]), Text(SavedFittingRules.Of(state, state.ActiveShip)));
    }

    [Fact]
    public void Things_elsewhere_count_as_missing_and_it_works_only_at_a_base_with_the_right_ship()
    {
        var (state, id) = Equipped();
        HangarRules.UnequipAll(state);
        state.Station = 110;
        Assert.Contains(SavedFittingRules.Missing(state, state.Fittings[0], state.ActiveShip), part => part.ToString() == "Laser3x3");
        Assert.Equal(HangarError.WrongShip, Refusal(ShipType.Lancer));
        state.Station = 504;
        Assert.Equal(HangarError.NoHangar, SavedFittingRules.Apply(state, id).Error);
        state.Station = 0;
        Assert.Equal(HangarError.NotDocked, SavedFittingRules.BuyMissing(state, id).Error);
        Assert.Equal(HangarError.NoSuchFitting, SavedFittingRules.Apply(state, 9999).Error);

        HangarError Refusal(ShipType type)
        {
            HangarRules.BuyShip(state, type);
            return SavedFittingRules.Apply(state, id, state.Ships[^1].Id).Error;
        }
    }

    [Fact]
    public void What_the_skills_do_not_allow_stays_in_the_inventory_and_is_not_sold()
    {
        var (state, id) = Equipped();
        HangarRules.UnequipAll(state);
        state.Without(SkillType.Laser);
        Assert.True(SavedFittingRules.Apply(state, id).Ok);
        Assert.Equal([ItemType.Laser1, ItemType.Laser1], state.ItemsOn(state.ActiveShip).Select(item => item.Type));
        state.Items.RemoveAll(item => item.Type == ItemType.Laser3);
        Assert.Equal(SkillType.Laser, SavedFittingRules.BuyMissing(state, id).Missing.Skill);
    }

    [Fact]
    public void They_are_named_renamed_and_deleted()
    {
        var (state, id) = Equipped();
        var renamed = SavedFittingRules.Of(state, state.ActiveShip);
        (renamed.Id, renamed.Name) = (id, "  Uzun\nbir ad ki otuz iki harften çok daha uzun ");
        Assert.True(SavedFittingRules.Save(state, renamed).Ok);
        Assert.Equal("Uzunbir ad ki otuz iki harften ç", Assert.Single(state.Fittings).Name);
        renamed = SavedFittingRules.Of(state, state.ActiveShip);
        (renamed.Id, renamed.Name) = (id, " \t ");
        Assert.Equal(HangarError.InvalidName, SavedFittingRules.Save(state, renamed).Error);
        (renamed.Id, renamed.Name) = (777, "Yok");
        Assert.Equal(HangarError.NoSuchFitting, SavedFittingRules.Save(state, renamed).Error);
        while (state.Fittings.Count < SavedFittingRules.MaxFittings) state.Keep();
        (renamed.Id, renamed.Name) = (0, "Fazla");
        Assert.Equal(HangarError.TooManyFittings, SavedFittingRules.Save(state, renamed).Error);
        Assert.True(SavedFittingRules.Delete(state, id).Ok);
        Assert.Equal(HangarError.NoSuchFitting, SavedFittingRules.Delete(state, id).Error);
    }

    /// <summary>The client sends the whole fitting, so whatever is in it must be checked.</summary>
    [Fact]
    public void What_does_not_go_on_the_ship_is_refused()
    {
        SavedFitting Good() => new()
        {
            Name = "A", Ship = ShipType.Bastion, Weapons = [ItemType.Laser1], Pet = true, PetLasers = [ItemType.Laser1], Modules = [PetModule.Collect],
            Drones = [new FittedDrone { Type = DroneType.Spark, Lasers = [ItemType.Laser1] }],
        };
        Assert.True(SavedFittingRules.Fits(Good()));
        var bad = new List<Action<SavedFitting>>
        {
            fitting => fitting.Ship = ShipType.Ikarus,
            fitting => fitting.Ship = ShipType.Lancer, // too weak for a drone and a pet
            fitting => fitting.Weapons = Enumerable.Repeat(ItemType.Laser1, 8).ToList(),
            fitting => fitting.Weapons = [(ItemType)250],
            fitting => fitting.Drones[0].Lasers.Add(ItemType.Laser1),
            fitting => fitting.Drones[0].Lasers = [ItemType.RocketLauncher1],
            fitting => fitting.Drones[0].Type = (DroneType)99,
            fitting => fitting.Drones = Enumerable.Range(0, 11).Select(_ => new FittedDrone { Type = DroneType.Spark }).ToList(),
            fitting => fitting.Pet = false,
            fitting => fitting.PetLasers = [ItemType.MiningLaser1],
            fitting => fitting.Modules = [PetModule.Collect, PetModule.Collect],
            fitting => fitting.Modules = [(PetModule)99],
        };
        foreach (var spoil in bad)
        {
            var fitting = Good();
            spoil(fitting);
            Assert.False(SavedFittingRules.Fits(fitting));
            Assert.False(SavedFittingRules.Save(Hangars.Veteran(), fitting).Ok);
        }
    }

    [Fact]
    public void Fittings_are_saved_and_count_as_owned()
    {
        var (state, _) = Equipped();
        var json = HangarJson.Write(state);
        var load = HangarJson.Load(json, 0);
        Assert.Empty(load.Losses);
        Assert.Equal(Text(state.Fittings[0]), Text(load.State!.Fittings[0]));
        SavedFittingRules.Delete(state, state.Fittings[0].Id);
        Assert.False(HangarJson.SameOwnership(json, HangarJson.Write(state)));
    }
}
