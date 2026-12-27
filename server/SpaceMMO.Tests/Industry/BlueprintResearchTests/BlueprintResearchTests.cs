using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class BlueprintResearchTests
{
    /// <summary>A pilot with money, plenty of parts and the original blueprint, without the skills that shorten or add jobs.</summary>
    private static (HangarState State, OwnedBlueprint Original) Researcher(Product product)
    {
        var state = Hangars.Veteran(credits: 1_000_000_000).Without(SkillType.Research, SkillType.MassProduction);
        foreach (var part in RefineCatalog.All) state.Here().Parts[part] = 100_000;
        Assert.True(IndustryRules.BuyBlueprint(state, product).Ok);
        return (state, state.BlueprintFor(product)!);
    }

    private static void FinishAndCollect(HangarState state)
    {
        foreach (var job in state.Jobs) job.EndsMs = 0;
        Assert.True(IndustryRules.Collect(state, 0).Ok);
    }

    [Fact]
    public void Researching_everything_takes_days_for_a_laser_and_weeks_for_the_admiral()
    {
        var builds = ResearchCatalog.Builds(JobKind.ResearchMaterial, 0, 10) + ResearchCatalog.Builds(JobKind.ResearchTime, 0, 10);
        var state = Hangars.Veteran().Without(SkillType.Research);
        var day = TimeSpan.FromDays(1).TotalMilliseconds;
        Assert.InRange(IndustryRules.ResearchMs(state, ItemType.Laser6, builds) / day, 2.5, 3.5);
        Assert.InRange(IndustryRules.ResearchMs(state, ShipType.Admiral, builds) / day, 20, 25);
        var steps = Enumerable.Range(0, 10).Sum(level => ResearchCatalog.Builds(JobKind.ResearchTime, level, 1));
        Assert.Equal(ResearchCatalog.Builds(JobKind.ResearchTime, 0, 10), steps, 6); // one by one or at once
        state.Skills.Set(SkillType.Research, 5);
        Assert.InRange(IndustryRules.ResearchMs(state, ShipType.Admiral, builds) / day, 15, 20);
    }

    [Fact]
    public void Research_saves_parts_and_time_once_collected()
    {
        var (state, plan) = Researcher(ItemType.Laser6);
        var credits = state.Credits;
        var started = IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchMaterial, 10);
        Assert.True(started.Ok);
        Assert.Equal("job:research-material:item:Laser6:10", started.Reference);
        Assert.Equal(credits - started.Spent.Credits, state.Credits);
        Assert.Equal(0, plan.MaterialLevel);
        Assert.Equal(HangarError.JobNotDone, IndustryRules.Collect(state, 0).Error);
        Assert.Equal(HangarError.BlueprintInUse, IndustryRules.StartJob(state, plan.Id, 1).Error);
        FinishAndCollect(state);
        Assert.Equal((10, 0), (plan.MaterialLevel, plan.TimeLevel));
        Assert.True(state.Skills.XpIn(SkillType.Research) > 0);
        Assert.Equal(HangarError.MaxLevel, IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchMaterial, 1).Error);

        Assert.True(IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchTime, 4).Ok);
        FinishAndCollect(state);
        Assert.True(IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchTime, 6).Ok);
        FinishAndCollect(state);
        Assert.Equal(10, plan.TimeLevel);

        var cables = state.PartCount(PartType.CableLoom);
        Assert.True(IndustryRules.StartJob(state, plan.Id, 1).Ok);
        Assert.Equal(cables - 90, state.PartCount(PartType.CableLoom)); // 100 without research
        Assert.Equal(IndustryRules.DurationMs(state, ItemType.Laser6, 1) * 0.8, state.Jobs[0].DurationMs, 1.0);
        Assert.True(IndustryRules.Cancel(state, state.Jobs[0].Id).Ok);
        Assert.Equal(cables, state.PartCount(PartType.CableLoom));
    }

    [Fact]
    public void Researched_parts_round_up_once_and_the_runs_offered_can_be_paid()
    {
        Assert.Equal([(PartType.CableLoom, 5), (PartType.PowerCell, 2)], BlueprintCatalog.Cost(ItemType.Laser1, 1, 10));
        Assert.Equal([(PartType.CableLoom, 45), (PartType.PowerCell, 18)], BlueprintCatalog.Cost(ItemType.Laser1, 10, 10));
        var random = new Random(5);
        foreach (var product in BlueprintCatalog.All)
            for (var level = 0; level <= ResearchCatalog.MaxLevel; level++)
            {
                var parts = RefineCatalog.All.ToDictionary(part => part, _ => random.Next(0, 5000));
                var most = BlueprintCatalog.RunsFrom(parts, product, level);
                Assert.All(BlueprintCatalog.Cost(product, most, level), cost => Assert.True(cost.Count <= parts[cost.Part]));
                Assert.Contains(BlueprintCatalog.Cost(product, most + 1, level), cost => cost.Count > parts[cost.Part]);
            }
    }

    [Fact]
    public void One_blueprint_is_studied_at_a_time_beside_the_building()
    {
        var (state, plan) = Researcher(ItemType.Laser1);
        IndustryRules.BuyBlueprint(state, ShipType.Lancer);
        var ship = state.BlueprintFor(ShipType.Lancer)!;
        Assert.True(IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchTime, 1).Ok);
        Assert.Equal(HangarError.BlueprintInUse, IndustryRules.StartCopying(state, plan.Id, 1, 1).Error);
        Assert.Equal(HangarError.NoResearchSlot, IndustryRules.StartResearch(state, ship.Id, JobKind.ResearchTime, 1).Error);
        Assert.Equal(HangarError.NoResearchSlot, IndustryRules.StartCopying(state, ship.Id, 1, 1).Error);
        Assert.True(IndustryRules.StartJob(state, ship.Id, 1).Ok);
    }

    [Fact]
    public void What_cannot_be_studied_takes_nothing()
    {
        var (state, plan) = Researcher(ItemType.Laser1);
        var credits = state.Credits;
        Assert.Equal(HangarError.NoBlueprint, IndustryRules.StartResearch(state, 9999, JobKind.ResearchTime, 1).Error);
        Assert.Equal(HangarError.UnknownItem, IndustryRules.StartResearch(state, plan.Id, JobKind.Copy, 1).Error);
        Assert.Equal(HangarError.UnknownItem, IndustryRules.StartResearch(state, plan.Id, (JobKind)77, 1).Error);
        foreach (var levels in new[] { 0, -1, 11, int.MaxValue })
            Assert.Equal(HangarError.InvalidCount, IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchTime, levels).Error);
        foreach (var (runs, copies) in new[] { (0, 1), (11, 1), (1, 0), (1, 11), (int.MaxValue, int.MaxValue), (-1, -1) })
            Assert.Equal(HangarError.InvalidCount, IndustryRules.StartCopying(state, plan.Id, runs, copies).Error);
        state.Credits = 1;
        Assert.Equal(HangarError.NotEnoughCredits, IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchMaterial, 1).Error);
        state.Credits = credits;
        state.Without(SkillType.Production);
        Assert.True(IndustryRules.StartResearch(state, plan.Id, JobKind.ResearchMaterial, 1).Ok); // LZ-1 asks for no level
        Assert.DoesNotContain(state.Blueprints, owned => owned.IsCopy);
    }

    [Fact]
    public void A_copy_builds_its_runs_beside_the_original_and_is_gone_with_the_last()
    {
        var (state, plan) = Researcher(ItemType.Laser1);
        state.Skills.Set(SkillType.MassProduction, 1);
        plan.MaterialLevel = 5;
        Assert.True(IndustryRules.StartCopying(state, plan.Id, 6, 2).Ok);
        FinishAndCollect(state);
        var copies = state.Blueprints.Where(owned => owned.IsCopy).ToList();
        Assert.Equal([(6, 5, 0), (6, 5, 0)], copies.Select(owned => (owned.RunsLeft!.Value, owned.MaterialLevel, owned.TimeLevel)));
        Assert.Same(plan, state.BlueprintFor(ItemType.Laser1)); // still the original

        Assert.Equal(HangarError.NotOriginal, IndustryRules.StartCopying(state, copies[0].Id, 1, 1).Error);
        Assert.Equal(HangarError.NotOriginal, IndustryRules.StartResearch(state, copies[0].Id, JobKind.ResearchTime, 1).Error);
        Assert.Equal(HangarError.NotEnoughRuns, IndustryRules.StartJob(state, copies[0].Id, 7).Error);
        Assert.True(IndustryRules.StartJob(state, copies[0].Id, 4).Ok);
        Assert.True(IndustryRules.StartJob(state, plan.Id, 1).Ok);
        Assert.Equal(HangarError.BlueprintInUse, IndustryRules.DiscardCopy(state, copies[0].Id).Error);
        FinishAndCollect(state);
        Assert.Equal(2, copies[0].RunsLeft);

        // Called off, the runs come back; collected, the last ones take the copy with them.
        Assert.True(IndustryRules.StartJob(state, copies[0].Id, 2).Ok);
        state.Normalize();
        Assert.Contains(copies[0], state.Blueprints);
        Assert.True(IndustryRules.Cancel(state, state.Jobs[0].Id).Ok);
        Assert.Equal(2, copies[0].RunsLeft);
        Assert.True(IndustryRules.StartJob(state, copies[0].Id, 2).Ok);
        FinishAndCollect(state);
        Assert.DoesNotContain(copies[0], state.Blueprints);

        Assert.Equal("discarded:item:Laser1:6", IndustryRules.DiscardCopy(state, copies[1].Id).Reference);
        Assert.Equal(HangarError.NotAllowed, IndustryRules.DiscardCopy(state, plan.Id).Error);
        Assert.Same(plan, Assert.Single(state.Blueprints));
    }

    [Fact]
    public void Copies_have_a_limit_and_those_being_made_count()
    {
        var (state, plan) = Researcher(ItemType.Laser1);
        for (var i = 0; i < ResearchCatalog.MaxCopies - 5; i++) IndustryRules.AddFoundCopy(state, ItemType.Laser2, 1);
        Assert.Equal(HangarError.TooManyCopies, IndustryRules.StartCopying(state, plan.Id, 1, 6).Error);
        Assert.True(IndustryRules.StartCopying(state, plan.Id, 1, 5).Ok);
        Assert.Equal(0, IndustryRules.CopyRoom(state));
    }

    [Fact]
    public void A_copy_found_needs_the_production_level_to_be_used()
    {
        var state = HangarState.CreateStarter(1_000_000);
        foreach (var part in RefineCatalog.All) state.Here().Parts[part] = 1000;
        Assert.Equal("found:item:Laser3:4", IndustryRules.AddFoundCopy(state, ItemType.Laser3, 4));
        var copy = Assert.Single(state.Blueprints);
        Assert.Null(state.BlueprintFor(ItemType.Laser3));
        Assert.Equal(HangarError.SkillTooLow, IndustryRules.StartJob(state, copy.Id, 1).Error);
        state.Skills.Set(SkillType.Production, 2);
        Assert.True(IndustryRules.StartJob(state, copy.Id, 1).Ok);
    }

    [Fact]
    public void Mass_production_adds_jobs_and_learns_from_building()
    {
        var (state, plan) = Researcher(ItemType.Laser1);
        Assert.Equal(1, IndustryRules.JobSlots(state));
        IndustryRules.StartJob(state, plan.Id, 100);
        FinishAndCollect(state);
        Assert.Equal(1165, state.Skills.XpIn(SkillType.MassProduction), 1);
        state.Skills.Set(SkillType.MassProduction, 5);
        Assert.Equal(6, IndustryRules.JobSlots(state));
    }

    [Fact]
    public void Everything_collected_at_once_goes_into_the_log_line_by_line()
    {
        var (state, plan) = Researcher(ItemType.Laser1);
        IndustryRules.BuyBlueprint(state, ItemType.Laser2);
        IndustryRules.StartCopying(state, plan.Id, 10, 2);
        IndustryRules.StartJob(state, state.BlueprintFor(ItemType.Laser2)!.Id, 3);
        foreach (var job in state.Jobs) job.EndsMs = 0;
        Assert.Equal(["delivered:copy:item:Laser1:10x2", "delivered:item:Laser2:3"], IndustryRules.LogLines(IndustryRules.Collect(state, 0).Reference));
        Assert.Empty(IndustryRules.LogLines(""));
        Assert.Empty(IndustryRules.LogLines("blueprint:item:Laser1"));
    }
}
