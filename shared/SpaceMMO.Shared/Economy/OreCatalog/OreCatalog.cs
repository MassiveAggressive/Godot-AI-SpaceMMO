namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Ores: single crystals that grow in the ore fields of 5-3 (<c>World.MapCatalog.PirateFields</c>). A ship sent onto
/// one picks it up (one unit); the outpost station on 5-2 buys them all for energy
/// (<see cref="HangarRules.SellOres"/>), the pirates' currency (<see cref="HangarState.Energy"/>).
/// </summary>
public static class OreCatalog
{
    private static readonly Dictionary<OreType, OreStats> Ores = new()
    {
        [OreType.Quartz] = new("Kuvars", 1, 60),
        [OreType.Amethyst] = new("Ametist", 3, 30),
        [OreType.Plasmite] = new("Plazmit", 10, 10),
    };

    /// <summary>All ores, in display order.</summary>
    public static readonly IReadOnlyList<OreType> All = Ores.Keys.ToList();

    public static bool IsKnown(OreType type) => Ores.ContainsKey(type);

    public static OreStats Get(OreType type) =>
        Ores.TryGetValue(type, out var stats) ? stats : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ore.");

    /// <summary>A random ore, by the weights: common ones more often.</summary>
    public static OreType Roll(Random random)
    {
        var roll = random.Next(Ores.Values.Sum(ore => ore.Weight));
        foreach (var (type, stats) in Ores)
        {
            if (roll < stats.Weight) return type;
            roll -= stats.Weight;
        }
        return OreType.Quartz;
    }
}
