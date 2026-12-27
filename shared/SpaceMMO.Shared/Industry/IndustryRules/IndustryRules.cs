using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// The refinery, which turns materials in the inventory of the station the pilot is at (<see cref="HangarState.Depot"/>) into parts at once, and the jobs that build things of the parts with a blueprint
/// (<see cref="IndustryJob"/>, in real time). Parts, blueprints and jobs are at one station, as everything a pilot owns: a job takes the parts of the
/// base the pilot is at, and what it makes comes into that base's inventory. All of it works only at a base station; that the ship is at
/// one is the server's check.
/// </summary>
public static class IndustryRules
{
    /// <summary>What starting a job costs: this share of what its parts are worth (percent).</summary>
    public const int FeePercent = 5;
    /// <summary>Production XP for each credit the parts of a collected job are worth.</summary>
    public const double XpPerCredit = 0.02;
    /// <summary>The same for the support skills: refining (the parts made), mass production (the job's) and research (the builds it took).</summary>
    public const double SupportXpPerCredit = 0.01;
    /// <summary>How much of its recipe's parts an item taken apart gives back (percent).</summary>
    public const int DismantlePercent = 50;

    /// <summary>How many building jobs run at once.</summary>
    public static int JobSlots(HangarState state) =>
        1 + (int)Math.Round(SkillBonuses.Total(state.Skills, BonusKind.JobSlots, state.ActiveType) * 100);

    /// <summary>How many blueprints are researched or copied at once, beside the building.</summary>
    public const int ResearchSlots = 1;

    /// <summary>How much of the material ends up in the parts with the pilot's skills (percent).</summary>
    public static int YieldPercent(HangarState state) => RefineCatalog.BaseYieldPercent
        + (int)Math.Round(SkillBonuses.Total(state.Skills, BonusKind.RefineYield, state.ActiveType) * 100);

    /// <summary>The most runs of a product in one job.</summary>
    public static int MaxRuns(Product product) => product.Kind switch
    {
        ProductKind.Item or ProductKind.Ammo => 100,
        ProductKind.Drone => 50,
        ProductKind.Ship or ProductKind.Pet => 10,
        _ => 1,
    };

    /// <summary>
    /// Makes <paramref name="count"/> of a part from the materials in this station's inventory: all of them or none. The refining skill
    /// learns by what they are worth.
    /// </summary>
    public static HangarResult Refine(HangarState state, PartType type, int count, double xpFactor = 1)
    {
        if (!RefineCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count <= 0 || count > int.MaxValue - state.PartCount(type)) return HangarError.InvalidCount;
        if (state.StoreAt(Place.AtStation(state.Station)) is not { } store) return HangarError.NotDocked;
        var yield = YieldPercent(state);
        if (count > RefineCatalog.MaxParts(type, state.Depot, yield)) return HangarError.NotEnoughMaterials;
        foreach (var (material, units) in RefineCatalog.Cost(type, count, yield)) Economy.Store.Take(store.Materials, material, (int)units);
        store.Add(type, count);
        Learn(state, SkillType.Refining, RefineCatalog.ValueOf(type) * (double)count * SupportXpPerCredit * xpFactor);
        return HangarError.None;
    }

    /// <summary>What one item of a model gives back when taken apart (empty: it has no recipe, or too small a one).</summary>
    public static IReadOnlyList<(PartType Part, int Count)> PartsBack(ItemType type) => !BlueprintCatalog.IsKnown(type) ? []
        : BlueprintCatalog.Get(type).Parts.Select(part => (part.Part, part.Count * DismantlePercent / 100)).Where(part => part.Item2 > 0).ToList();

    /// <summary>The items of a model that can be taken apart: those within reach that are fitted to nothing.</summary>
    public static IEnumerable<OwnedItem> Spare(HangarState state, ItemType type) =>
        state.Items.Where(item => item.Type == type && item.IsStored && !item.Free && state.IsHere(item));

    /// <summary>Takes <paramref name="count"/> unfitted items of a model apart: half of their parts go into the station's inventory.</summary>
    public static HangarResult Dismantle(HangarState state, ItemType type, int count)
    {
        if (state.StoreAt(Place.AtStation(state.Station)) is not { } store) return HangarError.NotDocked;
        var parts = PartsBack(type);
        if (parts.Count == 0) return HangarError.CannotDismantle;
        if (count < 1) return HangarError.InvalidCount;
        var items = Spare(state, type).Take(count).ToHashSet();
        if (items.Count < count) return HangarError.NotOwned;
        state.Items.RemoveAll(items.Contains);
        foreach (var (part, back) in parts) store.Add(part, (long)back * count);
        return new HangarResult(HangarError.None, Reference: $"{DismantledReference}{(Product)type}:{count}");
    }

    private static void Learn(HangarState state, SkillType skill, double xp)
    {
        if (SkillRules.AddXp(state.Skills, skill, xp) > 0) QuestRules.CheckSkills(state);
    }

    /// <summary>The most runs one job builds with a blueprint: a copy not more than it is good for.</summary>
    public static int MaxRuns(OwnedBlueprint blueprint) => Math.Min(MaxRuns(blueprint.Product), blueprint.RunsLeft ?? int.MaxValue);

    /// <summary>The runs the parts at this station are enough for (not more than one job takes).</summary>
    public static int RunsInStock(HangarState state, OwnedBlueprint blueprint) =>
        Math.Min(MaxRuns(blueprint), BlueprintCatalog.RunsFrom(state.Parts, blueprint.Product, blueprint.MaterialLevel));

    /// <summary>The credits starting a job costs.</summary>
    public static long Fee(Product product, int runs, int materialLevel = 0) =>
        BlueprintCatalog.ValueOf(BlueprintCatalog.Cost(product, runs, materialLevel)) * FeePercent / 100;

    /// <summary>What research or copying that takes as long as <paramref name="builds"/> builds costs: as much as building for that long.</summary>
    public static long ResearchFee(Product product, double builds) =>
        (long)(BlueprintCatalog.ValueOf(BlueprintCatalog.Cost(product, 1)) * builds * FeePercent / 100);

    /// <summary>How long (real time, ms) a job takes with the pilot's skills.</summary>
    public static long DurationMs(HangarState state, Product product, int runs, int timeLevel = 0) =>
        Duration(state, product, runs * (100 - ResearchCatalog.TimePercent * timeLevel) / 100.0, BonusKind.ProductionTime);

    /// <summary>How long (real time, ms) research or copying of <paramref name="builds"/> builds takes with the pilot's skills.</summary>
    public static long ResearchMs(HangarState state, Product product, double builds) =>
        Duration(state, product, builds, BonusKind.ResearchTime);

    private static long Duration(HangarState state, Product product, double builds, BonusKind shorter)
    {
        var faster = 1.0 - SkillBonuses.Total(state.Skills, shorter, state.ActiveType);
        return Math.Max(1000, (long)Math.Round(BlueprintCatalog.Get(product).Minutes * 60_000 * builds * faster / state.JobSpeed));
    }

    /// <summary>Buys an original blueprint into this station's inventory, unless one is within reach already.</summary>
    public static HangarResult BuyBlueprint(HangarState state, Product product)
    {
        if (!BlueprintCatalog.IsKnown(product)) return HangarError.UnknownItem;
        if (state.Station == 0) return HangarError.NotDocked;
        if (!state.AtBase) return HangarError.NoHangar;
        if (state.BlueprintFor(product) is not null) return HangarError.AlreadyOwned;
        if (HangarRules.Locked(state, BlueprintCatalog.Needs(product)) is { } locked) return locked;
        var price = BlueprintCatalog.Price(product);
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.Blueprints.Add(new OwnedBlueprint { Id = state.NextItemId++, Product = product, At = state.Storage });
        return new HangarResult(HangarError.None, new Payment(Credits: price), $"blueprint:{product}");
    }

    /// <summary>
    /// Starts building <paramref name="runs"/> runs of a blueprint here: takes the parts, the fee and, of a copy, the runs now. A blueprint out of a
    /// ship's hold is put into the station's inventory for it.
    /// </summary>
    public static HangarResult StartJob(HangarState state, int blueprintId, int runs)
    {
        if (state.StoreAt(Place.AtStation(state.Station)) is not { } store) return HangarError.NotDocked;
        if (state.FindBlueprint(blueprintId) is not { } blueprint) return HangarError.NoBlueprint;
        if (!state.IsHere(blueprint.At)) return HangarError.NotHere;
        var product = blueprint.Product;
        if (HangarRules.Locked(state, BlueprintCatalog.Needs(product)) is { } locked) return locked;
        if (state.IsInUse(blueprint)) return HangarError.BlueprintInUse;
        if (runs < 1 || runs > MaxRuns(product)) return HangarError.InvalidCount;
        if (runs > blueprint.RunsLeft) return HangarError.NotEnoughRuns;
        if (state.Jobs.Count(job => job.IsBuild) >= JobSlots(state)) return HangarError.NoJobSlot;
        var count = runs * BlueprintCatalog.Get(product).Batch;
        if (NoRoomFor(state, product, count) is var full && full != HangarError.None) return full;
        if (runs > RunsInStock(state, blueprint)) return HangarError.NotEnoughParts;
        var fee = Fee(product, runs, blueprint.MaterialLevel);
        if (state.Credits < fee) return HangarError.NotEnoughCredits;

        state.Credits -= fee;
        blueprint.RunsLeft -= runs; // (an original has none to count)
        blueprint.At = Place.AtStation(state.Station);
        var duration = DurationMs(state, product, runs, blueprint.TimeLevel);
        var job = new IndustryJob
        {
            Id = state.NextItemId++, Station = state.Station, Blueprint = blueprintId, Product = product, Runs = runs, Count = count,
            DurationMs = duration, EndsMs = HangarState.UtcNowMs() + duration,
        };
        foreach (var (part, taken) in BlueprintCatalog.Cost(product, runs, blueprint.MaterialLevel))
        {
            job.Parts[part] = Economy.Store.Take(store.Parts, part, taken);
        }
        state.Jobs.Add(job);
        return new HangarResult(HangarError.None, new Payment(Credits: fee), $"job:{product}:{count}");
    }

    /// <summary>Researches an original blueprint by <paramref name="levels"/> levels: fewer parts or less time from then on.</summary>
    public static HangarResult StartResearch(HangarState state, int blueprintId, JobKind research, int levels)
    {
        if (research is not (JobKind.ResearchMaterial or JobKind.ResearchTime)) return HangarError.UnknownItem;
        if (Studied(state, blueprintId, out var blueprint) is { Ok: false } refused) return refused;
        var from = blueprint.LevelOf(research);
        if (from >= ResearchCatalog.MaxLevel) return HangarError.MaxLevel;
        if (levels < 1 || levels > ResearchCatalog.MaxLevel - from) return HangarError.InvalidCount;
        return StartStudy(state, blueprint, research, runs: from + levels, count: levels, ResearchCatalog.Builds(research, from, levels));
    }

    /// <summary>Makes <paramref name="copies"/> copies of an original blueprint, each good for <paramref name="runs"/> runs.</summary>
    public static HangarResult StartCopying(HangarState state, int blueprintId, int runs, int copies)
    {
        if (Studied(state, blueprintId, out var blueprint) is { Ok: false } refused) return refused;
        if (runs < 1 || runs > MaxCopyRuns(blueprint.Product) || copies < 1 || copies > ResearchCatalog.MaxCopiesAtOnce)
            return HangarError.InvalidCount;
        if (copies > CopyRoom(state)) return HangarError.TooManyCopies;
        return StartStudy(state, blueprint, JobKind.Copy, runs, copies, ResearchCatalog.BuildsOfCopies(runs, copies));
    }

    /// <summary>The most runs of one copy (never more than one job builds).</summary>
    public static int MaxCopyRuns(Product product) => Math.Min(ResearchCatalog.MaxCopyRuns, MaxRuns(product));

    /// <summary>How many more copies the pilot may have; those being made count.</summary>
    public static int CopyRoom(HangarState state) => Math.Max(0, ResearchCatalog.MaxCopies
        - state.Blueprints.Count(blueprint => blueprint.IsCopy) - state.Jobs.Where(job => job.Kind == JobKind.Copy).Sum(job => job.Count));

    /// <summary>Whether a blueprint can be researched or copied now.</summary>
    private static HangarResult Studied(HangarState state, int blueprintId, out OwnedBlueprint blueprint)
    {
        blueprint = state.FindBlueprint(blueprintId)!;
        if (state.Station == 0) return HangarError.NotDocked;
        if (blueprint is null) return HangarError.NoBlueprint;
        if (!state.IsHere(blueprint.At)) return HangarError.NotHere;
        if (blueprint.IsCopy) return HangarError.NotOriginal;
        if (HangarRules.Locked(state, BlueprintCatalog.Needs(blueprint.Product)) is { } locked) return locked;
        if (state.IsInUse(blueprint)) return HangarError.BlueprintInUse;
        return state.Jobs.Count(job => !job.IsBuild) >= ResearchSlots ? HangarError.NoResearchSlot : HangarError.None;
    }

    private static HangarResult StartStudy(HangarState state, OwnedBlueprint blueprint, JobKind kind, int runs, int count, double builds)
    {
        var fee = ResearchFee(blueprint.Product, builds);
        if (state.Credits < fee) return HangarError.NotEnoughCredits;
        state.Credits -= fee;
        blueprint.At = Place.AtStation(state.Station);
        var duration = ResearchMs(state, blueprint.Product, builds);
        var job = new IndustryJob
        {
            Id = state.NextItemId++, Station = state.Station, Kind = kind, Blueprint = blueprint.Id, Product = blueprint.Product, Runs = runs, Count = count,
            DurationMs = duration, EndsMs = HangarState.UtcNowMs() + duration,
        };
        state.Jobs.Add(job);
        return new HangarResult(HangarError.None, new Payment(Credits: fee), $"job:{Describe(job)}");
    }

    /// <summary>Throws a copy within reach away (not one a job is running with).</summary>
    public static HangarResult DiscardCopy(HangarState state, int blueprintId)
    {
        if (state.FindBlueprint(blueprintId) is not { } blueprint) return HangarError.NoBlueprint;
        if (!blueprint.IsCopy) return HangarError.NotAllowed;
        if (!state.IsHere(blueprint.At)) return HangarError.NotHere;
        if (state.IsInUse(blueprint)) return HangarError.BlueprintInUse;
        state.Blueprints.Remove(blueprint);
        return new HangarResult(HangarError.None, Reference: $"{DiscardedReference}{blueprint.Product}:{blueprint.RunsLeft}");
    }

    /// <summary>Whether a copy found out in space can be taken: the ship's hold has room (<see cref="CopyRoom"/> is asked when it drops).</summary>
    public static bool HasRoomForCopy(HangarState state) => state.CargoRoom >= OwnedBlueprint.Volume;

    /// <summary>
    /// A copy found in a creature's box: into the ship's hold (<see cref="HasRoomForCopy"/> is asked before). Returns what the transaction
    /// log says.
    /// </summary>
    public static string AddFoundCopy(HangarState state, Product product, int runs)
    {
        state.Blueprints.Add(new OwnedBlueprint { Id = state.NextItemId++, Product = product, RunsLeft = runs, At = Place.InShip(state.ActiveShip) });
        return $"{FoundReference}{product}:{runs}";
    }

    /// <summary>A job for the transaction log: "item:Laser1:3", "research-material:item:Laser1:5", "copy:item:Laser1:10x2".</summary>
    private static string Describe(IndustryJob job) => job.Kind switch
    {
        JobKind.Build => $"{job.Product}:{job.Count}",
        JobKind.ResearchMaterial => $"research-material:{job.Product}:{job.Runs}",
        JobKind.ResearchTime => $"research-time:{job.Product}:{job.Runs}",
        _ => $"copy:{job.Product}:{job.Runs}x{job.Count}",
    };

    /// <summary>
    /// Collects a finished job (<paramref name="jobId"/> 0: every one) of this station: what it built, copied or found out comes into the station's inventory,
    /// once, and the skills learn: production and mass production by what a build's parts were worth, research by how much building time it
    /// took (times <paramref name="xpFactor"/>, for test servers). A job there is no room for waits.
    /// </summary>
    public static HangarResult Collect(HangarState state, int jobId, double xpFactor = 1)
    {
        if (state.Station == 0) return HangarError.NotDocked;
        if (jobId != 0 && state.Jobs.Find(job => job.Id == jobId) is var one)
        {
            if (one is null) return HangarError.NoSuchJob;
            if (one.Station != state.Station) return HangarError.NotHere;
        }
        var error = HangarError.JobNotDone;
        var delivered = new List<string>();
        foreach (var job in state.Jobs.Where(job => (jobId == 0 || job.Id == jobId) && job.Station == state.Station && job.IsDone).ToList())
        {
            if (job.IsBuild && NoRoomFor(state, job.Product, job.Count) is var full && full != HangarError.None)
            {
                error = full;
                continue;
            }
            state.Jobs.Remove(job);
            delivered.Add(Describe(job));
            var blueprint = state.FindBlueprint(job.Blueprint);
            if (!job.IsBuild)
            {
                if (blueprint is not null) FinishStudy(state, job, blueprint, xpFactor);
                continue;
            }
            Deliver(state, job.Product, job.Count);
            if (blueprint is { RunsLeft: 0 }) state.Blueprints.Remove(blueprint);
            var worth = BlueprintCatalog.ValueOf(job.Parts.Select(part => (part.Key, part.Value)));
            Learn(state, SkillType.Production, worth * XpPerCredit * xpFactor);
            Learn(state, SkillType.MassProduction, worth * SupportXpPerCredit * xpFactor);
        }
        if (delivered.Count == 0) return error;
        return new HangarResult(HangarError.None, Reference: DeliveredReference + string.Join(",", delivered));
    }

    private static void FinishStudy(HangarState state, IndustryJob job, OwnedBlueprint blueprint, double xpFactor)
    {
        double builds;
        if (job.Kind == JobKind.Copy)
        {
            builds = ResearchCatalog.BuildsOfCopies(job.Runs, job.Count);
            for (var i = 0; i < job.Count; i++)
                state.Blueprints.Add(new OwnedBlueprint
                {
                    Id = state.NextItemId++, Product = job.Product, RunsLeft = job.Runs,
                    MaterialLevel = blueprint.MaterialLevel, TimeLevel = blueprint.TimeLevel, At = Place.AtStation(job.Station),
                });
        }
        else
        {
            builds = ResearchCatalog.Builds(job.Kind, job.Runs - job.Count, job.Count);
            if (job.Kind == JobKind.ResearchTime) blueprint.TimeLevel = job.Runs;
            else blueprint.MaterialLevel = job.Runs;
        }
        var worth = BlueprintCatalog.ValueOf(BlueprintCatalog.Cost(job.Product, 1)) * builds;
        Learn(state, SkillType.Research, worth * SupportXpPerCredit * xpFactor);
    }

    /// <summary>Calls a job of this station off, finished or not: the parts and the runs of a copy come back, the fee does not.</summary>
    public static HangarResult Cancel(HangarState state, int jobId)
    {
        if (state.Jobs.Find(job => job.Id == jobId) is not { } job) return HangarError.NoSuchJob;
        if (job.Station != state.Station || state.StoreAt(Place.AtStation(job.Station)) is not { } store) return HangarError.NotHere;
        state.Jobs.Remove(job);
        foreach (var (part, count) in job.Parts) store.Add(part, count);
        if (job.IsBuild && state.FindBlueprint(job.Blueprint) is { } blueprint) blueprint.RunsLeft += job.Runs;
        return new HangarResult(HangarError.None, Reference: $"{CancelledReference}{Describe(job)}");
    }

    /// <summary>How the references of these results start; nothing is paid, but the transaction log keeps them.</summary>
    public const string DeliveredReference = "delivered:";
    public const string CancelledReference = "cancelled:";
    public const string DismantledReference = "dismantled:";
    public const string DiscardedReference = "discarded:";
    public const string FoundReference = "found:";

    /// <summary>
    /// The lines of the transaction log for a result that paid nothing, one for each thing (empty: nothing to keep). They must be there to put a
    /// lost hangar together again.
    /// </summary>
    public static IEnumerable<string> LogLines(string reference)
    {
        if (reference.StartsWith(DeliveredReference, StringComparison.Ordinal))
            return reference[DeliveredReference.Length..].Split(',').Select(what => DeliveredReference + what);
        return new[] { CancelledReference, DismantledReference, DiscardedReference, FoundReference }
            .Any(start => reference.StartsWith(start, StringComparison.Ordinal)) ? [reference] : [];
    }

    /// <summary>Why the hangar cannot take this now (None: it can).</summary>
    private static HangarError NoRoomFor(HangarState state, Product product, int count) => product.Kind switch
    {
        ProductKind.Ship when state.Ships.Count + count > HangarRules.MaxShips => HangarError.TooManyShips,
        ProductKind.Ammo when state.StoreAt(state.Storage)!.Count((AmmoType)product.Type) + (long)count > HangarRules.MaxAmmo => HangarError.AmmoFull,
        _ => HangarError.None,
    };

    private static void Deliver(HangarState state, Product product, int count)
    {
        switch (product.Kind)
        {
            case ProductKind.Item:
                for (var i = 0; i < count; i++) state.AddItem((ItemType)product.Type);
                break;
            case ProductKind.Ship:
                for (var i = 0; i < count; i++) state.AddShip((ShipType)product.Type);
                break;
            case ProductKind.Drone:
                for (var i = 0; i < count; i++) state.AddDrone((DroneType)product.Type);
                break;
            case ProductKind.Ammo:
                state.StoreAt(state.Storage)!.Add((AmmoType)product.Type, count);
                break;
            case ProductKind.Pet:
                for (var i = 0; i < count; i++) state.AddPet();
                break;
        }
    }
}
