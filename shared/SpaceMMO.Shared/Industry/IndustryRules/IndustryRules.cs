using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// The station depot (<see cref="HangarState.Depot"/>, without a limit, the same one at both bases), the refinery,
/// which turns materials in the depot into parts at once, and the jobs that build things of the parts with a blueprint
/// (<see cref="IndustryJob"/>, in real time). All but buying blueprints works only at a base station; that the ship is at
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
        ProductKind.Drone => HangarRules.MaxDrones,
        ProductKind.Ship => 10,
        _ => 1,
    };

    /// <summary>
    /// Puts <paramref name="count"/> units (0: all) of a material (<paramref name="type"/> 0: of every one) from the holds
    /// into the depot. The ship's units go first, then the pet's.
    /// </summary>
    public static HangarResult Store(HangarState state, MaterialType type, int count)
    {
        if (type != 0 && !MaterialCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count < 0) return HangarError.InvalidCount;
        var types = type == 0 ? HangarRules.HeldMaterials(state).ToList() : [type];
        var stored = false;
        foreach (var material in types)
        {
            var units = state.AllMaterialCount(material);
            if (type != 0 && count > 0) units = Math.Min(units, count);
            units = Math.Min(units, int.MaxValue - state.DepotCount(material));
            if (units <= 0) continue;
            var left = HangarRules.Take(state.Materials, material, units);
            if (left > 0 && state is { PetAboard: true, Pet: { } pet }) HangarRules.Take(pet.Materials, material, left);
            state.Depot[material] = state.DepotCount(material) + units;
            stored = true;
        }
        return stored ? HangarError.None : HangarError.NotOwned;
    }

    /// <summary>Takes <paramref name="count"/> units (0: all) of a material out of the depot, as many as the ship's hold has room for.</summary>
    public static HangarResult Withdraw(HangarState state, MaterialType type, int count)
    {
        if (!MaterialCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count < 0) return HangarError.InvalidCount;
        var held = state.DepotCount(type);
        if (held <= 0) return HangarError.NotOwned;
        if (state.CargoRoom <= 0) return HangarError.HoldFull;
        var units = Math.Min(count == 0 ? held : Math.Min(count, held), state.CargoRoom);
        HangarRules.Take(state.Depot, type, units);
        state.Materials[type] = state.MaterialCount(type) + units;
        return HangarError.None;
    }

    /// <summary>
    /// Makes <paramref name="count"/> of a part from the materials in the depot: all of them or none. The refining skill
    /// learns by what they are worth.
    /// </summary>
    public static HangarResult Refine(HangarState state, PartType type, int count, double xpFactor = 1)
    {
        if (!RefineCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count <= 0 || count > int.MaxValue - state.PartCount(type)) return HangarError.InvalidCount;
        var yield = YieldPercent(state);
        if (count > RefineCatalog.MaxParts(type, state.Depot, yield)) return HangarError.NotEnoughMaterials;
        foreach (var (material, units) in RefineCatalog.Cost(type, count, yield)) HangarRules.Take(state.Depot, material, (int)units);
        state.Parts[type] = state.PartCount(type) + count;
        Learn(state, SkillType.Refining, RefineCatalog.ValueOf(type) * (double)count * SupportXpPerCredit * xpFactor);
        return HangarError.None;
    }

    /// <summary>What one item of a model gives back when taken apart (empty: it has no recipe, or too small a one).</summary>
    public static IReadOnlyList<(PartType Part, int Count)> PartsBack(ItemType type) => !BlueprintCatalog.IsKnown(type) ? []
        : BlueprintCatalog.Get(type).Parts.Select(part => (part.Part, part.Count * DismantlePercent / 100)).Where(part => part.Item2 > 0).ToList();

    /// <summary>The items of a model that can be taken apart: those fitted nowhere.</summary>
    public static IEnumerable<OwnedItem> Spare(HangarState state, ItemType type) =>
        state.Items.Where(item => item.Type == type && item.Fits.Count == 0);

    /// <summary>Takes <paramref name="count"/> unfitted items of a model apart: half of their parts go into the depot.</summary>
    public static HangarResult Dismantle(HangarState state, ItemType type, int count)
    {
        var parts = PartsBack(type);
        if (parts.Count == 0) return HangarError.CannotDismantle;
        if (count < 1) return HangarError.InvalidCount;
        var items = Spare(state, type).Take(count).ToHashSet();
        if (items.Count < count) return HangarError.NotOwned;
        state.Items.RemoveAll(items.Contains);
        foreach (var (part, back) in parts) AddParts(state, part, (long)back * count);
        return new HangarResult(HangarError.None, Reference: $"{DismantledReference}{(Product)type}:{count}");
    }

    private static void AddParts(HangarState state, PartType part, long count) =>
        state.Parts[part] = (int)Math.Min(int.MaxValue, state.PartCount(part) + count);

    private static void Learn(HangarState state, SkillType skill, double xp)
    {
        if (SkillRules.AddXp(state.Skills, skill, xp) > 0) QuestRules.CheckSkills(state);
    }

    /// <summary>The most runs one job builds with a blueprint: a copy not more than it is good for.</summary>
    public static int MaxRuns(OwnedBlueprint blueprint) => Math.Min(MaxRuns(blueprint.Product), blueprint.RunsLeft ?? int.MaxValue);

    /// <summary>The runs the parts in the depot are enough for (not more than one job takes).</summary>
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

    /// <summary>Buys an original blueprint (once).</summary>
    public static HangarResult BuyBlueprint(HangarState state, Product product)
    {
        if (!BlueprintCatalog.IsKnown(product)) return HangarError.UnknownItem;
        if (state.BlueprintFor(product) is not null) return HangarError.AlreadyOwned;
        if (HangarRules.Locked(state, BlueprintCatalog.Needs(product)) is { } locked) return locked;
        var price = BlueprintCatalog.Price(product);
        if (state.Credits < price) return HangarError.NotEnoughCredits;
        state.Credits -= price;
        state.Blueprints.Add(new OwnedBlueprint { Id = state.NextItemId++, Product = product });
        return new HangarResult(HangarError.None, new Payment(Credits: price), $"blueprint:{product}");
    }

    /// <summary>Starts building <paramref name="runs"/> runs of a blueprint: takes the parts, the fee and, of a copy, the runs now.</summary>
    public static HangarResult StartJob(HangarState state, int blueprintId, int runs)
    {
        if (state.Blueprints.Find(owned => owned.Id == blueprintId) is not { } blueprint) return HangarError.NoBlueprint;
        var product = blueprint.Product;
        if (HangarRules.Locked(state, BlueprintCatalog.Needs(product)) is { } locked) return locked;
        if (state.Jobs.Exists(job => job.Blueprint == blueprintId)) return HangarError.BlueprintInUse;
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
        var duration = DurationMs(state, product, runs, blueprint.TimeLevel);
        var job = new IndustryJob
        {
            Id = state.NextItemId++, Blueprint = blueprintId, Product = product, Runs = runs, Count = count,
            DurationMs = duration, EndsMs = HangarState.UtcNowMs() + duration,
        };
        foreach (var (part, taken) in BlueprintCatalog.Cost(product, runs, blueprint.MaterialLevel))
        {
            var left = state.PartCount(part) - taken;
            if (left > 0) state.Parts[part] = left;
            else state.Parts.Remove(part);
            job.Parts[part] = taken;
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
        blueprint = state.Blueprints.Find(owned => owned.Id == blueprintId)!;
        if (blueprint is null) return HangarError.NoBlueprint;
        if (blueprint.IsCopy) return HangarError.NotOriginal;
        if (HangarRules.Locked(state, BlueprintCatalog.Needs(blueprint.Product)) is { } locked) return locked;
        if (state.Jobs.Exists(job => job.Blueprint == blueprintId)) return HangarError.BlueprintInUse;
        return state.Jobs.Count(job => !job.IsBuild) >= ResearchSlots ? HangarError.NoResearchSlot : HangarError.None;
    }

    private static HangarResult StartStudy(HangarState state, OwnedBlueprint blueprint, JobKind kind, int runs, int count, double builds)
    {
        var fee = ResearchFee(blueprint.Product, builds);
        if (state.Credits < fee) return HangarError.NotEnoughCredits;
        state.Credits -= fee;
        var duration = ResearchMs(state, blueprint.Product, builds);
        var job = new IndustryJob
        {
            Id = state.NextItemId++, Kind = kind, Blueprint = blueprint.Id, Product = blueprint.Product, Runs = runs, Count = count,
            DurationMs = duration, EndsMs = HangarState.UtcNowMs() + duration,
        };
        state.Jobs.Add(job);
        return new HangarResult(HangarError.None, new Payment(Credits: fee), $"job:{Describe(job)}");
    }

    /// <summary>Throws a copy away (not one a job is running with).</summary>
    public static HangarResult DiscardCopy(HangarState state, int blueprintId)
    {
        if (state.Blueprints.Find(owned => owned.Id == blueprintId) is not { } blueprint) return HangarError.NoBlueprint;
        if (!blueprint.IsCopy) return HangarError.NotAllowed;
        if (state.Jobs.Exists(job => job.Blueprint == blueprintId)) return HangarError.BlueprintInUse;
        state.Blueprints.Remove(blueprint);
        return new HangarResult(HangarError.None, Reference: $"{DiscardedReference}{blueprint.Product}:{blueprint.RunsLeft}");
    }

    /// <summary>A copy found in a creature's box: into the pilot's blueprints. Returns what the transaction log says.</summary>
    public static string AddFoundCopy(HangarState state, Product product, int runs)
    {
        state.Blueprints.Add(new OwnedBlueprint { Id = state.NextItemId++, Product = product, RunsLeft = runs });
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
    /// Collects a finished job (<paramref name="jobId"/> 0: every one): what it built, copied or found out goes into the hangar,
    /// once, and the skills learn: production and mass production by what a build's parts were worth, research by how much building time it
    /// took (times <paramref name="xpFactor"/>, for test servers). A job there is no room for waits.
    /// </summary>
    public static HangarResult Collect(HangarState state, int jobId, double xpFactor = 1)
    {
        if (jobId != 0 && !state.Jobs.Exists(job => job.Id == jobId)) return HangarError.NoSuchJob;
        var error = HangarError.JobNotDone;
        var delivered = new List<string>();
        foreach (var job in state.Jobs.Where(job => (jobId == 0 || job.Id == jobId) && job.IsDone).ToList())
        {
            if (job.IsBuild && NoRoomFor(state, job.Product, job.Count) is var full && full != HangarError.None)
            {
                error = full;
                continue;
            }
            state.Jobs.Remove(job);
            delivered.Add(Describe(job));
            var blueprint = state.Blueprints.Find(owned => owned.Id == job.Blueprint);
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
                    MaterialLevel = blueprint.MaterialLevel, TimeLevel = blueprint.TimeLevel,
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

    /// <summary>Calls a job off, finished or not: the parts and the runs of a copy come back, the fee does not.</summary>
    public static HangarResult Cancel(HangarState state, int jobId)
    {
        if (state.Jobs.Find(job => job.Id == jobId) is not { } job) return HangarError.NoSuchJob;
        state.Jobs.Remove(job);
        foreach (var (part, count) in job.Parts) AddParts(state, part, count);
        if (job.IsBuild && state.Blueprints.Find(owned => owned.Id == job.Blueprint) is { } blueprint) blueprint.RunsLeft += job.Runs;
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
        ProductKind.Drone when state.Drones.Count + count > HangarRules.MaxDrones => HangarError.TooManyDrones,
        ProductKind.Ammo when state.AmmoCount((AmmoType)product.Type) + count > HangarRules.MaxAmmo => HangarError.AmmoFull,
        ProductKind.Pet when state.Pet is not null => HangarError.AlreadyOwned,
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
                state.Ammo[(AmmoType)product.Type] = state.AmmoCount((AmmoType)product.Type) + count;
                break;
            case ProductKind.Pet:
                state.Pet = new OwnedPet();
                break;
        }
    }
}
