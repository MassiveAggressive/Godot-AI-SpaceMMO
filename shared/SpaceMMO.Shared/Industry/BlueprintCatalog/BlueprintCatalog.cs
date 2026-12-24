using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using static SpaceMMO.Shared.Industry.PartType;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// Everything that can be built and what it takes, to be balanced here. The parts are worth about 60% of the shop price
/// (at what their materials sell for); with the refinery's waste and the fee (<see cref="IndustryRules.FeePercent"/>)
/// building costs a little less than the shop, but always more than a sale or the insurance pays back
/// (<c>BlueprintCatalogTests</c> watches over that). The models of the first two tiers take only the three parts whose
/// materials are found on the factions' maps. Not built: the Eter models, pet modules and formations.
/// </summary>
public static class BlueprintCatalog
{
    private static readonly Dictionary<Product, Blueprint> Blueprints = new()
    {
        [ItemType.Laser1] = new(0, 2, 1, (CableLoom, 5), (PowerCell, 2)),
        [ItemType.Laser2] = new(1, 5, 1, (CableLoom, 19), (PowerCell, 11)),
        [ItemType.Laser3] = new(2, 15, 1, (CableLoom, 40), (PowerCell, 20), (FocusLens, 18)),
        [ItemType.Laser5] = new(3, 30, 1, (CableLoom, 60), (PowerCell, 45), (FocusLens, 45), (ControlCircuit, 20)),
        [ItemType.Laser6] = new(4, 60, 1, (CableLoom, 100), (PowerCell, 80), (FocusLens, 90), (ControlCircuit, 60), (ReactorCore, 18)),
        [ItemType.RocketLauncher1] = new(0, 4, 1, (HullPlate, 12), (PowerCell, 5)),
        [ItemType.RocketLauncher2] = new(1, 10, 1, (HullPlate, 45), (PowerCell, 21)),
        [ItemType.RocketLauncher4] = new(3, 30, 1, (HullPlate, 75), (PowerCell, 40), (ControlCircuit, 30)),
        [ItemType.RocketLauncher5] = new(4, 60, 1, (HullPlate, 95), (PowerCell, 75), (ControlCircuit, 80), (ReactorCore, 16)),
        [ItemType.MiningLaser1] = new(0, 2, 1, (CableLoom, 8), (PowerCell, 2)),
        [ItemType.MiningLaser2] = new(1, 8, 1, (CableLoom, 30), (PowerCell, 13)),
        [ItemType.MiningLaser3] = new(3, 30, 1, (CableLoom, 80), (PowerCell, 40), (FocusLens, 35)),
        [ItemType.MiningLaser4] = new(4, 60, 1, (CableLoom, 145), (PowerCell, 90), (FocusLens, 125), (ReactorCore, 20)),
        [ItemType.CrystalCutter1] = new(2, 15, 1, (HullPlate, 30), (PowerCell, 20), (FocusLens, 19)),
        [ItemType.CrystalCutter2] = new(3, 40, 1, (HullPlate, 65), (PowerCell, 55), (FocusLens, 55), (ControlCircuit, 25)),
        [ItemType.CrystalCutter3] = new(4, 90, 1, (HullPlate, 130), (PowerCell, 135), (FocusLens, 145), (ControlCircuit, 55), (ReactorCore, 30)),

        [AmmoType.Standard] = new(0, 1, 1000, (CableLoom, 5)),
        [AmmoType.Dense] = new(1, 1, 1000, (CableLoom, 5), (PowerCell, 2)),
        [AmmoType.Plasma] = new(2, 2, 1000, (CableLoom, 7), (FocusLens, 5)),
        [AmmoType.Rocket1] = new(0, 1, 100, (HullPlate, 1), (CableLoom, 4)),
        [AmmoType.Rocket2] = new(1, 2, 100, (HullPlate, 5), (PowerCell, 3)),
        [AmmoType.Rocket3] = new(2, 2, 100, (HullPlate, 9), (PowerCell, 7)),

        [ShipType.Lancer] = new(0, 10, 1, (HullPlate, 24), (CableLoom, 10), (PowerCell, 5)),
        [ShipType.Bastion] = new(2, 30, 1, (HullPlate, 110), (CableLoom, 50), (PowerCell, 32)),
        [ShipType.Falcon] = new(3, 75, 1, (HullPlate, 290), (CableLoom, 145), (PowerCell, 85), (ControlCircuit, 19)),
        [ShipType.Titan] = new(4, 180, 1, (HullPlate, 650), (CableLoom, 300), (PowerCell, 200), (ControlCircuit, 120)),
        [ShipType.Admiral] = new(5, 480, 1, (HullPlate, 1300), (CableLoom, 600), (PowerCell, 450), (ControlCircuit, 250), (ReactorCore, 85)),
        [ShipType.Mole] = new(0, 10, 1, (HullPlate, 40), (CableLoom, 11), (PowerCell, 8)),
        [ShipType.Mule] = new(2, 45, 1, (HullPlate, 260), (CableLoom, 70), (PowerCell, 55)),
        [ShipType.Mammoth] = new(4, 240, 1, (HullPlate, 950), (CableLoom, 360), (PowerCell, 220), (ControlCircuit, 65), (ReactorCore, 25)),

        [DroneType.Spark] = new(0, 10, 1, (HullPlate, 30), (CableLoom, 35), (PowerCell, 13)),
        [DroneType.Sentinel] = new(2, 30, 1, (HullPlate, 80), (CableLoom, 70), (PowerCell, 40), (ControlCircuit, 30)),
        [DroneType.Guardian] = new(4, 90, 1, (HullPlate, 210), (CableLoom, 180), (PowerCell, 110), (ControlCircuit, 95), (ReactorCore, 20)),

        [Product.Pet] = new(1, 30, 1, (HullPlate, 85), (CableLoom, 70), (PowerCell, 35)),
    };

    /// <summary>Everything that can be built, in display order.</summary>
    public static readonly IReadOnlyList<Product> All = Blueprints.Keys.ToList();

    public static bool IsKnown(Product product) => Blueprints.ContainsKey(product);

    public static Blueprint Get(Product product) =>
        Blueprints.TryGetValue(product, out var blueprint)
            ? blueprint
            : throw new ArgumentOutOfRangeException(nameof(product), product, "Nothing that can be built.");

    /// <summary>What one run's product costs in the shop.</summary>
    public static long ShopPrice(Product product) => product.Kind switch
    {
        ProductKind.Item => ItemCatalog.Get((ItemType)product.Type).Price,
        ProductKind.Ship => ShipCatalog.Get((ShipType)product.Type).Price,
        ProductKind.Drone => DroneCatalog.Get((DroneType)product.Type).Price,
        ProductKind.Ammo => AmmoCatalog.Get((AmmoType)product.Type).PricePerRound * Get(product).Batch,
        _ => PetCatalog.Price,
    };

    /// <summary>What the original blueprint costs (it can be used without limit): 5 times the product for ships and the pet, 10 times for the rest.</summary>
    public static long Price(Product product) =>
        ShopPrice(product) * (product.Kind is ProductKind.Ship or ProductKind.Pet ? 5 : 10);

    /// <summary>
    /// What buying the blueprint and building with it ask: the production level, and that the line the product belongs to
    /// is open. The levels needed to use the product do not matter: a builder need not be a fighter.
    /// </summary>
    public static IReadOnlyList<Requirement> Needs(Product product) =>
        UseOf(product).Select(need => need with { Level = 0 }).Append(new Requirement(SkillType.Production, Get(product).Tier)).ToList();

    private static IReadOnlyList<Requirement> UseOf(Product product) => product.Kind switch
    {
        ProductKind.Item => Requirements.For((ItemType)product.Type),
        ProductKind.Ship => Requirements.For((ShipType)product.Type),
        ProductKind.Drone => Requirements.For((DroneType)product.Type),
        ProductKind.Ammo => Requirements.For((AmmoType)product.Type),
        _ => Requirements.Pet,
    };

    /// <summary>The name of a product as players see it.</summary>
    public static string Name(Product product) => product.Kind switch
    {
        ProductKind.Item => ItemCatalog.Get((ItemType)product.Type).Name,
        ProductKind.Ship => ShipCatalog.Get((ShipType)product.Type).Name,
        ProductKind.Drone => $"{DroneCatalog.Get((DroneType)product.Type).Name} dronu",
        ProductKind.Ammo when AmmoCatalog.IsLaser((AmmoType)product.Type) => $"{AmmoCatalog.Get((AmmoType)product.Type).Name} cephane",
        ProductKind.Ammo => AmmoCatalog.Get((AmmoType)product.Type).Name,
        _ => PetCatalog.Name,
    };

    /// <summary>Whether the line the product belongs to (launchers, drones…) is open, whatever the levels.</summary>
    public static bool LineOpen(SkillState skills, Product product) =>
        UseOf(product).All(need => skills.IsOpen(SkillCatalog.Get(need.Skill).Line));

    /// <summary>
    /// The parts of <paramref name="runs"/> runs with a blueprint researched to <paramref name="materialLevel"/>. Rounded up
    /// once for the whole job, so small recipes gain from the research too when many are built.
    /// </summary>
    public static IEnumerable<(PartType Part, int Count)> Cost(Product product, int runs, int materialLevel = 0) =>
        Get(product).Parts.Select(part => (part.Part, (int)(((long)part.Count * runs * PartPercent(materialLevel) + 99) / 100)));

    /// <summary>How many runs <paramref name="parts"/> are enough for.</summary>
    public static int RunsFrom(IReadOnlyDictionary<PartType, int> parts, Product product, int materialLevel = 0) =>
        (int)Math.Min(int.MaxValue, Get(product).Parts.Min(part =>
            parts.GetValueOrDefault(part.Part) * 100L / (part.Count * PartPercent(materialLevel))));

    private static int PartPercent(int materialLevel) => 100 - ResearchCatalog.MaterialPercent * materialLevel;

    /// <summary>What parts are worth: the materials in them (without the refinery's waste) at what stations pay.</summary>
    public static long ValueOf(IEnumerable<(PartType Part, int Count)> parts) =>
        parts.Sum(part => RefineCatalog.ValueOf(part.Part) * part.Count);
}
