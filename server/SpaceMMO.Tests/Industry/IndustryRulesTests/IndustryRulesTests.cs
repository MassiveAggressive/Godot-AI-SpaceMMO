using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class IndustryRulesTests
{
    [Fact]
    public void Materials_go_into_the_depot_from_both_holds_the_ships_first()
    {
        var state = Hangars.VeteranWithHelpers(credits: 10_000_000);
        Assert.True(HangarRules.BuyPet(state).Ok);
        HangarRules.SetShipPet(state, state.Pets[^1].Id, true);
        state.Materials[MaterialType.Iron] = 30;
        state.ActivePet!.Materials[MaterialType.Iron] = 20;
        state.Materials[MaterialType.Quartz] = 4;

        Assert.True(IndustryRules.Store(state, MaterialType.Iron, 40).Ok);
        Assert.Equal((0, 10, 40), (state.MaterialCount(MaterialType.Iron), state.PetMaterialCount(MaterialType.Iron), state.DepotCount(MaterialType.Iron)));

        Assert.True(IndustryRules.Store(state, 0, 0).Ok); // everything
        Assert.Equal(50, state.DepotCount(MaterialType.Iron));
        Assert.Equal(4, state.DepotCount(MaterialType.Quartz));
        Assert.Empty(state.Materials);
        Assert.Empty(state.ActivePet.Materials);
        Assert.Equal(HangarError.NotOwned, IndustryRules.Store(state, 0, 0).Error);
        Assert.Equal(HangarError.UnknownItem, IndustryRules.Store(state, (MaterialType)200, 1).Error);
        Assert.Equal(HangarError.InvalidCount, IndustryRules.Store(state, MaterialType.Iron, -1).Error);
    }

    [Fact]
    public void A_full_depot_keeps_the_rest_in_the_hold()
    {
        var state = Hangars.Veteran();
        state.Depot[MaterialType.Iron] = int.MaxValue - 5;
        state.Materials[MaterialType.Iron] = 8;
        Assert.True(IndustryRules.Store(state, MaterialType.Iron, 0).Ok);
        Assert.Equal(int.MaxValue, state.DepotCount(MaterialType.Iron));
        Assert.Equal(3, state.MaterialCount(MaterialType.Iron));
    }

    [Fact]
    public void Taking_out_of_the_depot_stops_at_the_holds_room()
    {
        var state = Hangars.Veteran();
        var stored = state.CargoCapacity + 100;
        state.Depot[MaterialType.Iron] = stored;
        Assert.True(IndustryRules.Withdraw(state, MaterialType.Iron, 10).Ok);
        Assert.Equal(10, state.MaterialCount(MaterialType.Iron));
        Assert.True(IndustryRules.Withdraw(state, MaterialType.Iron, 0).Ok);
        Assert.Equal(state.CargoCapacity, state.MaterialCount(MaterialType.Iron));
        Assert.Equal(100, state.DepotCount(MaterialType.Iron));
        Assert.Equal(HangarError.HoldFull, IndustryRules.Withdraw(state, MaterialType.Iron, 1).Error);
        Assert.Equal(HangarError.NotOwned, IndustryRules.Withdraw(state, MaterialType.Copper, 1).Error);
        Assert.Equal(HangarError.InvalidCount, IndustryRules.Withdraw(state, MaterialType.Iron, -1).Error);
    }

    [Fact]
    public void Refining_takes_the_material_and_the_waste_from_the_depot()
    {
        var state = Hangars.Veteran().Without(SkillType.Refining);
        state.Depot[MaterialType.Iron] = 286; // 10 plates: 200 / 0.7 = 285.7
        state.Depot[MaterialType.Nickel] = 100; // 50 / 0.7 = 71.4
        state.Materials[MaterialType.Iron] = 500; // what is in the hold does not count
        Assert.Equal(10, RefineCatalog.MaxParts(PartType.HullPlate, state.Depot, IndustryRules.YieldPercent(state)));
        Assert.Equal(HangarError.NotEnoughMaterials, IndustryRules.Refine(state, PartType.HullPlate, 11).Error);
        Assert.Equal(286, state.DepotCount(MaterialType.Iron)); // a refusal takes nothing

        Assert.True(IndustryRules.Refine(state, PartType.HullPlate, 10).Ok);
        Assert.Equal(10, state.PartCount(PartType.HullPlate));
        Assert.Equal((0, 28), (state.DepotCount(MaterialType.Iron), state.DepotCount(MaterialType.Nickel)));

        Assert.Equal(HangarError.InvalidCount, IndustryRules.Refine(state, PartType.HullPlate, 0).Error);
        Assert.Equal(HangarError.InvalidCount, IndustryRules.Refine(state, PartType.HullPlate, int.MaxValue).Error);
        Assert.Equal(HangarError.UnknownItem, IndustryRules.Refine(state, (PartType)99, 1).Error);
    }

    [Fact]
    public void The_most_parts_offered_can_always_be_made_and_one_more_cannot()
    {
        var random = new Random(3);
        foreach (var type in RefineCatalog.All)
            for (var i = 0; i < 300; i++)
            {
                var yield = 70 + 4 * (i % 6);
                var depot = RefineCatalog.Get(type).Inputs.ToDictionary(input => input.Material, _ => random.Next(0, 5000));
                var most = RefineCatalog.MaxParts(type, depot, yield);
                Assert.All(RefineCatalog.Cost(type, most, yield), cost => Assert.True(cost.Units <= depot[cost.Material]));
                Assert.Contains(RefineCatalog.Cost(type, most + 1, yield), cost => cost.Units > depot[cost.Material]);
            }
    }

    [Fact]
    public void Refining_teaches_its_skill_and_the_skill_wastes_less()
    {
        var state = HangarState.CreateStarter();
        state.Skills.Set(SkillType.Production, 1);
        Assert.Equal(70, IndustryRules.YieldPercent(state));
        state.Depot[MaterialType.Iron] = state.Depot[MaterialType.Nickel] = 1_000_000;
        Assert.True(IndustryRules.Refine(state, PartType.HullPlate, 100).Ok);
        Assert.Equal(140, state.Skills.XpIn(SkillType.Refining), 3); // 100 plates of 140
        Assert.Equal((1, 74), (state.Skills.Level(SkillType.Refining), IndustryRules.YieldPercent(state)));
        state.Skills.Set(SkillType.Refining, 5);
        Assert.Equal(90, IndustryRules.YieldPercent(state));

        state.Skills.Set(SkillType.Production, 0); // the main skill opens it
        state.Without(SkillType.Refining);
        Assert.True(IndustryRules.Refine(state, PartType.HullPlate, 100).Ok);
        Assert.Equal(0, state.Skills.XpIn(SkillType.Refining));
    }

    [Fact]
    public void Items_taken_apart_give_half_their_parts_back()
    {
        var state = HangarState.CreateStarter(100_000_000);
        for (var i = 0; i < 4; i++) state.Items.Add(new OwnedItem { Id = 800 + i, Type = ItemType.Laser1 });
        var eter = new OwnedItem { Id = 900, Type = ItemType.Laser4 };
        state.Items.Add(eter);
        var items = state.Items.Count;
        Assert.Equal(HangarError.NotOwned, IndustryRules.Dismantle(state, ItemType.Laser1, 5).Error); // the fitted three do not count
        Assert.Equal(HangarError.InvalidCount, IndustryRules.Dismantle(state, ItemType.Laser1, 0).Error);
        Assert.Equal(HangarError.CannotDismantle, IndustryRules.Dismantle(state, eter.Type, 1).Error);
        Assert.Equal(HangarError.CannotDismantle, IndustryRules.Dismantle(state, (ItemType)250, 1).Error);
        Assert.Equal(items, state.Items.Count);

        var done = IndustryRules.Dismantle(state, ItemType.Laser1, 3);
        Assert.Equal((HangarError.None, "dismantled:item:Laser1:3"), (done.Error, done.Reference));
        Assert.Equal(["dismantled:item:Laser1:3"], IndustryRules.LogLines(done.Reference));
        Assert.Equal((6, 3), (state.PartCount(PartType.CableLoom), state.PartCount(PartType.PowerCell)));
        Assert.Equal(items - 3, state.Items.Count);
        Assert.Equal(3, state.ItemsOn(state.ActiveShip).Count());
    }

    [Fact]
    public void Losing_the_ship_leaves_the_depot_alone()
    {
        var state = Hangars.Veteran();
        state.Depot[MaterialType.Iron] = 70;
        state.Parts[PartType.CableLoom] = 3;
        state.Materials[MaterialType.Iron] = 5;
        HangarRules.LoseShip(state);
        Assert.Equal(0, state.MaterialCount(MaterialType.Iron));
        Assert.Equal(70, state.DepotCount(MaterialType.Iron));
        Assert.Equal(3, state.PartCount(PartType.CableLoom));
    }
}
