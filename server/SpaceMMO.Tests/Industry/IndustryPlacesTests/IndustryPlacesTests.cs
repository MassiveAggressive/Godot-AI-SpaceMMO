using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Tests;

/// <summary>Parts, blueprints and jobs are at one station, as everything else.</summary>
public class IndustryPlacesTests
{
    private const int OtherBase = 110;

    private static Place HoldOf(HangarState state) => Place.InShip(state.ActiveShip);

    private static (HangarState State, OwnedBlueprint Blueprint) Builder()
    {
        var state = Hangars.Veteran(credits: 100_000_000);
        foreach (var part in RefineCatalog.All) state.Here().Parts[part] = 1_000;
        Assert.True(IndustryRules.BuyBlueprint(state, ItemType.Laser1).Ok);
        return (state, state.Blueprints[0]);
    }

    [Fact]
    public void A_job_takes_what_is_at_its_base_and_is_collected_and_called_off_only_there()
    {
        var (state, blueprint) = Builder();
        Assert.Equal(Hangars.Home, blueprint.At);
        Assert.True(IndustryRules.StartJob(state, blueprint.Id, 2).Ok);
        var job = state.Jobs.Single();
        Assert.Equal(Hangars.Home.Id, job.Station);
        Assert.Equal(990, state.Stations[Hangars.Home.Id].Count(PartType.CableLoom));
        job.EndsMs = 0;

        state.Station = OtherBase;
        Assert.Equal(0, state.PartCount(PartType.CableLoom));
        Assert.Equal(HangarError.NotHere, IndustryRules.Collect(state, job.Id).Error);
        Assert.Equal(HangarError.JobNotDone, IndustryRules.Collect(state, 0).Error);
        Assert.Equal(HangarError.NotHere, IndustryRules.Cancel(state, job.Id).Error);
        state.Station = 0;
        Assert.Equal(HangarError.NotDocked, IndustryRules.Collect(state, 0).Error);

        state.Station = Hangars.Home.Id;
        Assert.True(IndustryRules.Collect(state, 0).Ok);
        Assert.Equal([Hangars.Home, Hangars.Home], state.Items.TakeLast(2).Select(item => item.At));
    }

    [Fact]
    public void A_blueprint_is_used_where_it_is_and_another_can_be_bought_at_another_base()
    {
        var (state, blueprint) = Builder();
        state.Station = OtherBase;
        state.Here().Parts[PartType.CableLoom] = state.Here().Parts[PartType.PowerCell] = 100;
        Assert.Null(state.BlueprintFor(ItemType.Laser1));
        Assert.Equal(HangarError.NotHere, IndustryRules.StartJob(state, blueprint.Id, 1).Error);
        Assert.Equal(HangarError.NotHere, IndustryRules.StartResearch(state, blueprint.Id, JobKind.ResearchTime, 1).Error);
        Assert.True(IndustryRules.BuyBlueprint(state, ItemType.Laser1).Ok);
        Assert.Equal(HangarError.AlreadyOwned, IndustryRules.BuyBlueprint(state, ItemType.Laser1).Error);
        state.Station = 504; // the outpost builds nothing
        Assert.Equal(HangarError.NoHangar, IndustryRules.BuyBlueprint(state, ItemType.Laser2).Error);
        state.Station = 0;
        Assert.Equal(HangarError.NotDocked, IndustryRules.BuyBlueprint(state, ItemType.Laser2).Error);
    }

    [Fact]
    public void Carried_in_the_hold_a_blueprint_and_parts_work_at_another_base()
    {
        var (state, blueprint) = Builder();
        var room = state.CargoRoom;
        Assert.True(StorageRules.Move(state, [blueprint.Id], [Goods.Of(PartType.CableLoom, 50), Goods.Of(PartType.PowerCell, 20)], Hangars.Home, HoldOf(state)).Ok);
        Assert.Equal(room - 71, state.CargoRoom);
        state.Station = OtherBase;
        Assert.Equal(HangarError.NotEnoughParts, IndustryRules.StartJob(state, blueprint.Id, 1).Error); // parts have to be unloaded
        Assert.True(StorageRules.Move(state, [], [Goods.Of(PartType.CableLoom), Goods.Of(PartType.PowerCell)], HoldOf(state), state.Storage).Ok);
        Assert.True(IndustryRules.StartJob(state, blueprint.Id, 1).Ok);
        Assert.Equal(Place.AtStation(OtherBase), blueprint.At); // out of the hold: the job needs it
        Assert.Equal(HangarError.BlueprintInUse, StorageRules.Move(state, [blueprint.Id], [], state.Storage, HoldOf(state)).Error);
        Assert.True(IndustryRules.Cancel(state, state.Jobs[0].Id).Ok);
        Assert.Equal(50, state.PartCount(PartType.CableLoom));
        Assert.True(StorageRules.Move(state, [blueprint.Id], [], state.Storage, HoldOf(state)).Ok);
    }

    [Fact]
    public void Refining_and_taking_apart_leave_the_parts_at_the_station()
    {
        var state = Hangars.Veteran(credits: 1_000_000);
        state.Station = OtherBase;
        state.Here().Materials[MaterialType.Copper] = state.Here().Materials[MaterialType.Iron] = 1_000;
        Assert.True(IndustryRules.Refine(state, PartType.CableLoom, 5).Ok);
        HangarRules.BuyItem(state, ItemType.Laser1);
        Assert.True(IndustryRules.Dismantle(state, ItemType.Laser1, 1).Ok);
        Assert.Equal(7, state.Stations[OtherBase].Count(PartType.CableLoom));
        state.Station = Hangars.Home.Id;
        Assert.Empty(state.Parts);
        StorageRules.BringAll(state);
        Assert.Equal(7, state.PartCount(PartType.CableLoom));
    }

    [Fact]
    public void Copies_come_to_the_station_of_the_job()
    {
        var (state, blueprint) = Builder();
        Assert.True(IndustryRules.StartCopying(state, blueprint.Id, 2, 3).Ok);
        state.Jobs[0].EndsMs = 0;
        Assert.True(IndustryRules.Collect(state, 0).Ok);
        Assert.All(state.Blueprints, one => Assert.Equal(Hangars.Home, one.At));
        Assert.Equal(4, state.Blueprints.Count);
        state.Station = OtherBase;
        Assert.Equal(HangarError.NotHere, IndustryRules.DiscardCopy(state, state.Blueprints[^1].Id).Error);
    }
}
