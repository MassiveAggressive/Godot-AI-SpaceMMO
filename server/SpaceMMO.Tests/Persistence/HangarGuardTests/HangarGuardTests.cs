using System.Text.Json.Nodes;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>The hangar's protection: save format versions, data a load cannot keep, and when a save takes a history copy.</summary>
public class HangarGuardTests
{
    private static HangarState Equipped()
    {
        var state = Hangars.VeteranWithHelpers(credits: 2_000_000);
        HangarRules.BuyItem(state, ItemType.Laser2, 3);
        HangarRules.BuyDrone(state, DroneType.Spark);
        HangarRules.SetShipDrone(state, 0, true);
        HangarRules.BuyPet(state);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        HangarRules.BuyFormation(state, FormationCatalog.All.First(type => type != FormationType.Default));
        HangarRules.BuyAmmo(state, AmmoType.Plasma, 100);
        state.Materials[MaterialType.Lumen] = 5;
        return state;
    }

    [Fact]
    public void Saves_are_stamped_and_load_back_without_losses()
    {
        var json = HangarJson.Write(Equipped());
        var load = HangarJson.Load(json, credits: 0);

        Assert.Equal(HangarState.CurrentSchemaVersion, HangarJson.VersionOf(json));
        Assert.False(load.TooNew);
        Assert.Empty(load.Losses);
    }

    [Fact]
    public void Hangars_from_before_the_oldest_kept_format_start_over()
    {
        var node = JsonNode.Parse(HangarJson.Write(Equipped()))!.AsObject();
        node.Remove(nameof(HangarState.SchemaVersion)); // saved before versions were written
        var load = HangarJson.Load(node.ToJsonString(), credits: 5000);

        Assert.Equal(0, load.SavedVersion);
        Assert.True(load.Reset);
        Assert.Equal(HangarState.StarterCredits, load.State!.Credits);
        Assert.Equal([ShipType.Starter], load.State.Ships.Select(owned => owned.Type));
        Assert.Equal(3, load.State.Items.Count);
        Assert.Empty(load.State.Pets);

        // Saved again it is a current hangar: it does not start over twice.
        Assert.False(HangarJson.Load(HangarJson.Write(load.State), credits: 0).Reset);
    }

    [Fact]
    public void A_hangar_from_a_newer_version_is_refused()
    {
        var node = JsonNode.Parse(HangarJson.Write(Equipped()))!.AsObject();
        node[nameof(HangarState.SchemaVersion)] = HangarState.CurrentSchemaVersion + 1;
        var load = HangarJson.Load(node.ToJsonString(), credits: 0);

        Assert.True(load.TooNew);
        Assert.Null(load.State);
        Assert.Throws<InvalidOperationException>(() => HangarJson.Read(node.ToJsonString(), 0));
    }

    [Fact]
    public void Items_and_ammunition_the_game_no_longer_has_are_dropped_and_reported()
    {
        var state = Equipped();
        state.Items.Add(new OwnedItem { Id = 900, Type = (ItemType)80, At = Hangars.Home }); // a multi rocket launcher of format 3
        state.Ammo[AmmoType.Salvo1] = 40;
        var load = HangarJson.Load(HangarJson.Write(state), credits: 0);

        Assert.DoesNotContain(load.State!.Items, item => item.Id == 900);
        Assert.Equal(0, load.State.AmmoCount(AmmoType.Salvo1));
        Assert.Contains(load.Losses, loss => loss.StartsWith("eşya:"));
        Assert.Contains(load.Losses, loss => loss.StartsWith("cephane türü"));
    }

    [Fact]
    public void Unknown_fields_are_reported()
    {
        var node = JsonNode.Parse(HangarJson.Write(Equipped()))!.AsObject();
        node["PowerGrid"] = 120;
        var load = HangarJson.Load(node.ToJsonString(), credits: 0);

        Assert.NotNull(load.State);
        Assert.Contains(load.Losses, loss => loss.Contains("bilinmeyen veri"));
    }

    [Fact]
    public void Entries_dropped_by_normalizing_are_reported()
    {
        var node = JsonNode.Parse(HangarJson.Write(Equipped()))!.AsObject();
        node[nameof(HangarState.Formations)]!.AsArray().Add(250); // a formation this server does not know
        var load = HangarJson.Load(node.ToJsonString(), credits: 0);

        Assert.Contains(load.Losses, loss => loss.StartsWith("formasyon"));
    }

    [Fact]
    public void Play_alone_does_not_change_ownership()
    {
        var state = Equipped();
        state.Skills.Xp[SkillType.Shield] = 1500;
        var before = HangarJson.Write(state);
        HangarRules.BuyAmmo(state, AmmoType.Standard, 500);
        state.Materials[MaterialType.Lumen] = 9;
        state.Eter += 40;
        state.ActivePet!.Out = true;
        state.ActivePet.Materials[MaterialType.Iron] = 12;
        state.Skills.FreeXp += 7;
        state.Skills.Xp[SkillType.Shield] = 1600; // within level 2, as before

        Assert.True(HangarJson.SameOwnership(before, HangarJson.Write(state)));
    }

    [Fact]
    public void Buying_upgrading_or_fitting_changes_ownership()
    {
        var state = Equipped();
        var before = HangarJson.Write(state);
        HangarRules.BuyItem(state, ItemType.Laser1);
        Assert.False(HangarJson.SameOwnership(before, HangarJson.Write(state)));

        before = HangarJson.Write(state);
        state.Skills.Mastery[ItemType.Laser1] = Mastery.XpFor(1) - 1;
        Assert.True(HangarJson.SameOwnership(before, HangarJson.Write(state)));
        state.Skills.Mastery[ItemType.Laser1] = Mastery.XpFor(1); // a level
        Assert.False(HangarJson.SameOwnership(before, HangarJson.Write(state)));

        state.Skills.Set(SkillType.HullStrength, 1);
        before = HangarJson.Write(state);
        state.Skills.Set(SkillType.HullStrength, 2); // a skill level
        Assert.False(HangarJson.SameOwnership(before, HangarJson.Write(state)));
    }

    [Fact]
    public void Key_order_does_not_matter()
    {
        // The database's jsonb gives keys back in its own order.
        var json = HangarJson.Write(Equipped());
        var reversed = new JsonObject();
        foreach (var (key, value) in JsonNode.Parse(json)!.AsObject().Reverse().ToList())
            reversed[key] = value?.DeepClone();

        Assert.True(HangarJson.SameOwnership(json, reversed.ToJsonString()));
    }
}
