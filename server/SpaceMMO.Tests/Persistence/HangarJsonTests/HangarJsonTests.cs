using System.Text.Json.Nodes;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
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
        Assert.Equal((ShipId)ShipType.Starter, read.Items[0].Fit?.Ship);
        Assert.DoesNotContain("ActiveItems", json); // worked out, not stored
        Assert.DoesNotContain("IsStored", json);
        Assert.DoesNotContain("AllLinesOpen", json);
        Assert.Equal(state.NextItemId, read.NextItemId);
    }

    [Fact]
    public void The_depot_and_the_parts_are_kept_but_count_as_changing_all_the_time()
    {
        var state = Hangars.Veteran();
        var before = HangarJson.Write(state);
        state.Here().Materials[MaterialType.Iron] = 1200;
        state.Here().Parts[PartType.HullPlate] = 7;
        var json = HangarJson.Write(state);

        var load = HangarJson.Load(json, credits: 0);
        load.State!.Station = state.Station;
        Assert.Empty(load.Losses);
        Assert.Equal(1200, load.State!.DepotCount(MaterialType.Iron));
        Assert.Equal(7, load.State.PartCount(PartType.HullPlate));
        Assert.True(HangarJson.SameOwnership(before, json));
    }

    [Fact]
    public void Blueprints_and_jobs_are_saved_and_count_as_owned()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        var before = HangarJson.Write(state);
        Assert.True(IndustryRules.BuyBlueprint(state, ItemType.Laser1).Ok);
        var bought = HangarJson.Write(state);
        Assert.False(HangarJson.SameOwnership(before, bought));
        state.Here().Parts[PartType.CableLoom] = state.Here().Parts[PartType.PowerCell] = 100;
        Assert.True(IndustryRules.StartJob(state, state.Blueprints[0].Id, 4).Ok);
        var json = HangarJson.Write(state);
        Assert.False(HangarJson.SameOwnership(bought, json));

        var load = HangarJson.Load(json, credits: 0);
        Assert.Empty(load.Losses);
        var job = Assert.Single(load.State!.Jobs);
        Assert.Equal(Hangars.Home.Id, job.Station);
        load.State.Station = Hangars.Home.Id;
        Assert.Equal((ItemType.Laser1, 4, state.Jobs[0].EndsMs, 20), ((ItemType)job.Product.Type, job.Count, job.EndsMs, job.Parts[PartType.CableLoom]));
        Assert.Equal(state.Blueprints[0].Id, load.State.BlueprintFor(ItemType.Laser1)!.Id);
        Assert.True(load.State.NextItemId > job.Id);
    }

    [Fact]
    public void Research_and_copies_are_saved_and_older_blueprints_are_originals()
    {
        var state = Hangars.Veteran();
        state.Blueprints.Add(new OwnedBlueprint { Id = 900, Product = ItemType.Laser3, MaterialLevel = 3, TimeLevel = 7 });
        state.Blueprints.Add(new OwnedBlueprint { Id = 901, Product = ItemType.Laser3, RunsLeft = 4, MaterialLevel = 3 });
        var json = HangarJson.Write(state);
        var load = HangarJson.Load(json, credits: 0);
        Assert.Empty(load.Losses);
        Assert.Equal([(900, null, 3, 7), (901, 4, 3, 0)],
            load.State!.Blueprints.Select(plan => (plan.Id, plan.RunsLeft, plan.MaterialLevel, plan.TimeLevel)));

        // As version 14 wrote it: only the id and the product.
        var old = System.Text.RegularExpressions.Regex.Replace(json, "\"(RunsLeft|MaterialLevel|TimeLevel)\":[^,}]+,?", "").Replace(",}", "}");
        var plans = HangarJson.Load(old, credits: 0).State!.Blueprints;
        Assert.Equal(2, plans.Count);
        Assert.All(plans, plan => Assert.False(plan.IsCopy));
    }

    [Fact]
    public void Items_fitted_before_there_was_power_come_online_strongest_first()
    {
        var state = Hangars.Veteran(credits: 10_000_000);
        HangarRules.BuyShip(state, ShipType.Lancer);
        HangarRules.BuyItem(state, ItemType.Laser1);
        HangarRules.BuyItem(state, ItemType.Laser6, 4);
        var items = state.Items.TakeLast(5).ToList();
        foreach (var item in items) HangarRules.Equip(state, item.Id, ShipType.Lancer);
        var node = JsonNode.Parse(HangarJson.Write(state))!;
        node[nameof(HangarState.SchemaVersion)] = 12;
        foreach (var item in node[nameof(HangarState.Items)]!.AsArray().Select(item => item!.AsObject()))
        {
            // As it was saved then: a list of fits, without an order, and no place.
            var fit = item[nameof(OwnedItem.Fit)]?.DeepClone().AsObject();
            fit?.Remove(nameof(ItemFit.Order));
            item.Remove(nameof(OwnedItem.Fit));
            item.Remove(nameof(OwnedItem.At));
            item[nameof(OwnedItem.Fits)] = fit is null ? new JsonArray() : new JsonArray(fit);
        }

        var load = HangarJson.Load(node.ToJsonString(), credits: 0);
        Assert.Empty(load.Losses);
        Assert.False(load.Reset);
        Assert.Equal([.. items.Skip(1).Select(item => item.Id), items[0].Id],
            Fitting.Fitted(load.State!, ShipType.Lancer).Select(item => item.Id));
        Assert.Equal(items.Skip(1).Take(3).Select(item => item.Id), Fitting.Of(load.State!, ShipType.Lancer).Online.Order());
        // Once saved again the order stays.
        var again = HangarJson.Load(HangarJson.Write(load.State!), credits: 0).State!;
        Assert.Equal(items[0].Id, Fitting.Fitted(again, ShipType.Lancer)[^1].Id);
    }

    [Fact]
    public void Missing_hangar_is_the_starter_kit()
    {
        var read = HangarJson.Read(null, credits: 5);
        Assert.Equal(5 + HangarState.StarterCredits, read.Credits);
        Assert.Equal(3, read.ItemsOn(ShipType.Starter).Count());
    }
}
