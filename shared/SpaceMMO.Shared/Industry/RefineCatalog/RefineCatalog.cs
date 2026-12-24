using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Industry;

/// <summary>What the refinery makes: the materials each part takes and how much of them is wasted.</summary>
public static class RefineCatalog
{
    /// <summary>
    /// How much of the material ends up in the parts (percent) before the refining skill adds to it
    /// (<see cref="IndustryRules.YieldPercent"/>); the rest is wasted.
    /// </summary>
    public const int BaseYieldPercent = 70;

    private static readonly Dictionary<PartType, RefineRecipe> Recipes = new()
    {
        [PartType.HullPlate] = new("Gövde Plakası", (MaterialType.Iron, 20), (MaterialType.Nickel, 5)),
        [PartType.CableLoom] = new("Kablo Demeti", (MaterialType.Copper, 15), (MaterialType.Iron, 5)),
        [PartType.PowerCell] = new("Güç Hücresi", (MaterialType.Nickel, 10), (MaterialType.Aegit, 5)),
        [PartType.FocusLens] = new("Odak Merceği", (MaterialType.Gold, 5), (MaterialType.Lumen, 10)),
        [PartType.ControlCircuit] = new("Kontrol Devresi", (MaterialType.Gold, 5), (MaterialType.Platinum, 1)),
        [PartType.ReactorCore] = new("Reaktör Çekirdeği", (MaterialType.Platinum, 5), (MaterialType.Rhodium, 1), (MaterialType.Velox, 5)),
    };

    /// <summary>All parts, in display order.</summary>
    public static readonly IReadOnlyList<PartType> All = Recipes.Keys.ToList();

    public static bool IsKnown(PartType type) => Recipes.ContainsKey(type);

    public static RefineRecipe Get(PartType type) =>
        Recipes.TryGetValue(type, out var recipe)
            ? recipe
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown part.");

    /// <summary>
    /// The units of each material that <paramref name="count"/> parts take, the waste included. Rounded up once for the
    /// whole batch, so a big batch never costs more than the same parts made one by one.
    /// </summary>
    public static IEnumerable<(MaterialType Material, long Units)> Cost(PartType type, int count, int yieldPercent) =>
        Get(type).Inputs.Select(input => (input.Material, ((long)input.Units * count * 100 + yieldPercent - 1) / yieldPercent));

    /// <summary>What the materials in one part sell for, without the waste.</summary>
    public static long ValueOf(PartType type) => Get(type).Inputs.Sum(input => MaterialCatalog.Get(input.Material).SellPrice * input.Units);

    /// <summary>How many of a part <paramref name="materials"/> are enough for.</summary>
    public static int MaxParts(PartType type, IReadOnlyDictionary<MaterialType, int> materials, int yieldPercent) =>
        (int)Math.Min(int.MaxValue, Get(type).Inputs.Min(input =>
            (long)materials.GetValueOrDefault(input.Material) * yieldPercent / (input.Units * 100L)));
}
