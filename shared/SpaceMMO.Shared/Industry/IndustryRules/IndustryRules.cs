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

    /// <summary>How many jobs run at once.</summary>
    public static int JobSlots(HangarState state) => 1;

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

    /// <summary>Makes <paramref name="count"/> of a part from the materials in the depot: all of them or none.</summary>
    public static HangarResult Refine(HangarState state, PartType type, int count)
    {
        if (!RefineCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count <= 0 || count > int.MaxValue - state.PartCount(type)) return HangarError.InvalidCount;
        if (count > RefineCatalog.MaxParts(type, state.Depot)) return HangarError.NotEnoughMaterials;
        foreach (var (material, units) in RefineCatalog.Cost(type, count)) HangarRules.Take(state.Depot, material, (int)units);
        state.Parts[type] = state.PartCount(type) + count;
        return HangarError.None;
    }

    /// <summary>The runs the parts in the depot are enough for (not more than one job takes).</summary>
    public static int RunsInStock(HangarState state, Product product) =>
        Math.Min(MaxRuns(product), BlueprintCatalog.Get(product).Parts.Min(part => state.PartCount(part.Part) / part.Count));

    /// <summary>The credits starting a job costs.</summary>
    public static long Fee(Product product, int runs) =>
        BlueprintCatalog.ValueOf(BlueprintCatalog.Cost(product, runs)) * FeePercent / 100;

    /// <summary>How long (real time, ms) a job takes with the pilot's skills.</summary>
    public static long DurationMs(HangarState state, Product product, int runs)
    {
        var faster = 1.0 - SkillBonuses.Total(state.Skills, BonusKind.ProductionTime, state.ActiveType);
        return Math.Max(1000, (long)Math.Round(BlueprintCatalog.Get(product).Minutes * 60_000 * runs * faster / state.JobSpeed));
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

    /// <summary>Starts building <paramref name="runs"/> runs of a blueprint: takes the parts and the fee now.</summary>
    public static HangarResult StartJob(HangarState state, int blueprintId, int runs)
    {
        if (state.Blueprints.Find(owned => owned.Id == blueprintId) is not { } blueprint) return HangarError.NoBlueprint;
        var product = blueprint.Product;
        if (HangarRules.Locked(state, BlueprintCatalog.Needs(product)) is { } locked) return locked;
        if (runs < 1 || runs > MaxRuns(product)) return HangarError.InvalidCount;
        if (state.Jobs.Exists(job => job.Blueprint == blueprintId)) return HangarError.BlueprintInUse;
        if (state.Jobs.Count >= JobSlots(state)) return HangarError.NoJobSlot;
        var count = runs * BlueprintCatalog.Get(product).Batch;
        if (NoRoomFor(state, product, count) is var full && full != HangarError.None) return full;
        if (runs > RunsInStock(state, product)) return HangarError.NotEnoughParts;
        var fee = Fee(product, runs);
        if (state.Credits < fee) return HangarError.NotEnoughCredits;

        state.Credits -= fee;
        var duration = DurationMs(state, product, runs);
        var job = new IndustryJob
        {
            Id = state.NextItemId++, Blueprint = blueprintId, Product = product, Runs = runs, Count = count,
            DurationMs = duration, EndsMs = HangarState.UtcNowMs() + duration,
        };
        foreach (var (part, taken) in BlueprintCatalog.Cost(product, runs))
        {
            var left = state.PartCount(part) - taken;
            if (left > 0) state.Parts[part] = left;
            else state.Parts.Remove(part);
            job.Parts[part] = taken;
        }
        state.Jobs.Add(job);
        return new HangarResult(HangarError.None, new Payment(Credits: fee), $"job:{product}:{count}");
    }

    /// <summary>
    /// Collects a finished job (<paramref name="jobId"/> 0: every one): what it built goes into the hangar, once, and the
    /// production skill learns by what its parts were worth (times <paramref name="xpFactor"/>, for test servers). A job
    /// there is no room for waits.
    /// </summary>
    public static HangarResult Collect(HangarState state, int jobId, double xpFactor = 1)
    {
        if (jobId != 0 && !state.Jobs.Exists(job => job.Id == jobId)) return HangarError.NoSuchJob;
        var error = HangarError.JobNotDone;
        var delivered = new List<string>();
        var rose = false;
        foreach (var job in state.Jobs.Where(job => (jobId == 0 || job.Id == jobId) && job.IsDone).ToList())
        {
            if (NoRoomFor(state, job.Product, job.Count) is var full && full != HangarError.None)
            {
                error = full;
                continue;
            }
            state.Jobs.Remove(job);
            Deliver(state, job.Product, job.Count);
            delivered.Add($"{job.Product}:{job.Count}");
            var worth = BlueprintCatalog.ValueOf(job.Parts.Select(part => (part.Key, part.Value)));
            rose |= SkillRules.AddXp(state.Skills, SkillType.Production, worth * XpPerCredit * xpFactor) > 0;
        }
        if (delivered.Count == 0) return error;
        if (rose) QuestRules.CheckSkills(state);
        return new HangarResult(HangarError.None, Reference: DeliveredReference + string.Join(",", delivered));
    }

    /// <summary>Calls a job off, finished or not: the parts come back, the fee does not.</summary>
    public static HangarResult Cancel(HangarState state, int jobId)
    {
        if (state.Jobs.Find(job => job.Id == jobId) is not { } job) return HangarError.NoSuchJob;
        state.Jobs.Remove(job);
        foreach (var (part, count) in job.Parts)
            state.Parts[part] = (int)Math.Min(int.MaxValue, (long)state.PartCount(part) + count);
        return new HangarResult(HangarError.None, Reference: $"{CancelledReference}{job.Product}:{job.Count}");
    }

    /// <summary>How the references of these results start; nothing is paid, but the transaction log keeps them.</summary>
    public const string DeliveredReference = "delivered:";
    public const string CancelledReference = "cancelled:";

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
