using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class IndustryJobTests
{
    /// <summary>A pilot with money, plenty of parts and the blueprint.</summary>
    private static (HangarState State, int Blueprint) Builder(Product product)
    {
        var state = Hangars.Veteran(credits: 100_000_000);
        foreach (var part in RefineCatalog.All) state.Parts[part] = 100_000;
        Assert.True(IndustryRules.BuyBlueprint(state, product).Ok);
        return (state, state.BlueprintFor(product)!.Id);
    }

    private static void Finish(HangarState state)
    {
        foreach (var job in state.Jobs) job.EndsMs = 0;
    }

    [Fact]
    public void A_blueprint_costs_its_price_once_and_waits_for_the_skill()
    {
        var state = Hangars.Veteran(credits: 50_000);
        var bought = IndustryRules.BuyBlueprint(state, ItemType.Laser1);
        Assert.Equal((20_000, "blueprint:item:Laser1"), (bought.Spent.Credits, bought.Reference));
        Assert.Equal(30_000, state.Credits);
        Assert.Equal(HangarError.AlreadyOwned, IndustryRules.BuyBlueprint(state, ItemType.Laser1).Error);
        Assert.Equal(HangarError.NotEnoughCredits, IndustryRules.BuyBlueprint(state, ItemType.Laser2).Error);
        Assert.Equal(HangarError.UnknownItem, IndustryRules.BuyBlueprint(state, ItemType.Laser4).Error); // Eter: not built
        Assert.Equal(HangarError.UnknownItem, IndustryRules.BuyBlueprint(state, default).Error);

        state.Without(SkillType.Production);
        var refused = IndustryRules.BuyBlueprint(state, ItemType.Laser2);
        Assert.Equal((HangarError.SkillTooLow, new Requirement(SkillType.Production, 1)), (refused.Error, refused.Missing));
    }

    [Fact]
    public void A_builder_need_not_be_a_fighter_but_the_line_must_be_open()
    {
        var state = HangarState.CreateStarter(100_000_000);
        state.Skills.Set(SkillType.Production, 5);
        Assert.True(IndustryRules.BuyBlueprint(state, ItemType.Laser6).Ok);
        Assert.True(IndustryRules.BuyBlueprint(state, ShipType.Admiral).Ok);
        Assert.Equal(SkillType.Launcher, IndustryRules.BuyBlueprint(state, ItemType.RocketLauncher1).Missing.Skill);
        Assert.Equal(HangarError.SkillTooLow, IndustryRules.BuyBlueprint(state, DroneType.Spark).Error);
        Assert.Equal(HangarError.SkillTooLow, IndustryRules.BuyBlueprint(state, Product.Pet).Error);
    }

    [Fact]
    public void A_job_takes_parts_and_fee_at_the_start_and_delivers_once_when_its_time_is_over()
    {
        var (state, blueprint) = Builder(ItemType.Laser1);
        state.Without(SkillType.Production, SkillType.MassProduction);
        var (credits, items) = (state.Credits, state.Items.Count);

        var started = IndustryRules.StartJob(state, blueprint, 3);
        var fee = 3 * (5 * 125 + 2 * 270) * 5 / 100;
        Assert.Equal((fee, "job:item:Laser1:3"), (started.Spent.Credits, started.Reference));
        Assert.Equal(credits - fee, state.Credits);
        Assert.Equal((100_000 - 15, 100_000 - 6), (state.PartCount(PartType.CableLoom), state.PartCount(PartType.PowerCell)));
        var job = Assert.Single(state.Jobs);
        Assert.Equal(6 * 60_000, job.DurationMs);
        Assert.InRange(job.LeftMs, 6 * 60_000 - 5_000, 6 * 60_000);

        Assert.Equal(HangarError.JobNotDone, IndustryRules.Collect(state, job.Id).Error);
        Assert.Equal(HangarError.JobNotDone, IndustryRules.Collect(state, 0).Error);
        Finish(state);
        var collected = IndustryRules.Collect(state, 0);
        Assert.Equal((HangarError.None, "delivered:item:Laser1:3"), (collected.Error, collected.Reference));
        Assert.Equal(items + 3, state.Items.Count);
        Assert.Equal(3 * 1165 * IndustryRules.XpPerCredit, state.Skills.XpIn(SkillType.Production), 3);
        Assert.Equal(HangarError.NoSuchJob, IndustryRules.Collect(state, job.Id).Error); // not a second time
        Assert.Equal(items + 3, state.Items.Count);
    }

    [Fact]
    public void Every_product_is_delivered_into_its_place()
    {
        foreach (var product in BlueprintCatalog.All)
        {
            var (state, blueprint) = Builder(product);
            var type = product.Type;
            long Owned() => product.Kind switch
            {
                ProductKind.Item => state.Items.Count(item => item.Type == (ItemType)type),
                ProductKind.Ship => state.CountShips((ShipType)type),
                ProductKind.Drone => state.Drones.Count(drone => drone.Type == (DroneType)type),
                ProductKind.Ammo => state.AmmoCount((AmmoType)type),
                _ => state.Pet is null ? 0 : 1,
            };
            var before = Owned();
            Assert.True(IndustryRules.StartJob(state, blueprint, 1).Ok, product.ToString());
            Assert.Equal(before, Owned());
            Finish(state);
            Assert.True(IndustryRules.Collect(state, 0).Ok, product.ToString());
            Assert.Equal(before + BlueprintCatalog.Get(product).Batch, Owned());
        }
    }

    [Fact]
    public void What_cannot_start_takes_nothing()
    {
        var (state, blueprint) = Builder(ItemType.Laser1);
        state.Without(SkillType.MassProduction);
        IndustryRules.BuyBlueprint(state, ShipType.Lancer);
        var credits = state.Credits;
        Assert.Equal(HangarError.NoBlueprint, IndustryRules.StartJob(state, 9999, 1).Error);
        foreach (var runs in new[] { 0, -1, 101, int.MaxValue }) Assert.Equal(HangarError.InvalidCount, IndustryRules.StartJob(state, blueprint, runs).Error);
        state.Parts[PartType.PowerCell] = 3;
        Assert.Equal(1, IndustryRules.RunsInStock(state, state.BlueprintFor(ItemType.Laser1)!));
        Assert.Equal(HangarError.NotEnoughParts, IndustryRules.StartJob(state, blueprint, 2).Error);
        state.Credits = 57; // the fee is 58
        Assert.Equal(HangarError.NotEnoughCredits, IndustryRules.StartJob(state, blueprint, 1).Error);
        Assert.Equal((57, 3, 100_000), (state.Credits, state.PartCount(PartType.PowerCell), state.PartCount(PartType.CableLoom)));
        Assert.Empty(state.Jobs);

        state.Credits = credits;
        Assert.True(IndustryRules.StartJob(state, blueprint, 1).Ok);
        Assert.Equal(HangarError.BlueprintInUse, IndustryRules.StartJob(state, blueprint, 1).Error);
        state.Parts[PartType.PowerCell] = 100;
        var other = state.BlueprintFor(ShipType.Lancer)!.Id;
        Assert.Equal(HangarError.NoJobSlot, IndustryRules.StartJob(state, other, 1).Error);
    }

    [Fact]
    public void Calling_off_brings_the_parts_back_but_not_the_fee()
    {
        var (state, blueprint) = Builder(ItemType.Laser1);
        var credits = state.Credits;
        IndustryRules.StartJob(state, blueprint, 10);
        var cancelled = IndustryRules.Cancel(state, state.Jobs[0].Id);
        Assert.Equal("cancelled:item:Laser1:10", cancelled.Reference);
        Assert.Equal((100_000, 100_000), (state.PartCount(PartType.CableLoom), state.PartCount(PartType.PowerCell)));
        Assert.Equal(credits - IndustryRules.Fee(ItemType.Laser1, 10), state.Credits);
        Assert.Empty(state.Jobs);
        Assert.Equal(HangarError.NoSuchJob, IndustryRules.Cancel(state, 1).Error);
    }

    [Fact]
    public void A_pet_bought_meanwhile_leaves_the_job_to_be_called_off()
    {
        var (state, blueprint) = Builder(Product.Pet);
        Assert.True(IndustryRules.StartJob(state, blueprint, 1).Ok);
        Assert.True(HangarRules.BuyPet(state).Ok);
        Finish(state);
        Assert.Equal(HangarError.AlreadyOwned, IndustryRules.Collect(state, 0).Error);
        Assert.Single(state.Jobs);
        Assert.True(IndustryRules.Cancel(state, state.Jobs[0].Id).Ok);
        Assert.Equal(100_000, state.PartCount(PartType.HullPlate));
    }

    [Fact]
    public void The_skill_and_a_test_server_shorten_jobs()
    {
        var state = Hangars.Veteran();
        Assert.Equal((long)(60 * 60_000 * 0.8), IndustryRules.DurationMs(state, ItemType.Laser6, 1), 1.0); // level 5: 20%
        state.JobSpeed = 60;
        Assert.Equal((long)(60_000 * 0.8), IndustryRules.DurationMs(state, ItemType.Laser6, 1), 1.0);
    }

    [Fact]
    public void Losing_the_ship_leaves_blueprints_and_jobs_alone()
    {
        var (state, blueprint) = Builder(ItemType.Laser1);
        IndustryRules.StartJob(state, blueprint, 1);
        HangarRules.LoseShip(state);
        Assert.Single(state.Jobs);
        Assert.Single(state.Blueprints);
    }
}
