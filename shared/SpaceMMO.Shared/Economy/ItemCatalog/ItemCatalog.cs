namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every item the shop sells, each line from its weakest model up (one for every level of the line's skill, the last for
/// Eter). Client and server read the same table. On a ship every item needs some of its power and CPU
/// (<see cref="Fitting"/>), the stronger the more: a laser about as much power for the damage whatever its model, launchers and
/// mining tools more CPU than power.
/// </summary>
public static class ItemCatalog
{
    private static readonly Dictionary<ItemType, ItemStats> Items = new()
    {
        [ItemType.Laser1] = new("LZ-1 Lazer", ItemCategory.Laser, 2_000, Power: 20, Cpu: 20, DamageMin: 45, DamageMax: 65, Volume: 10),
        [ItemType.Laser2] = new("LZ-2 Lazer", ItemCategory.Laser, 9_000, Power: 25, Cpu: 25, DamageMin: 60, DamageMax: 85, Volume: 15),
        [ItemType.Laser3] = new("LZ-3 Lazer", ItemCategory.Laser, 30_000, Power: 32, Cpu: 30, DamageMin: 75, DamageMax: 105, Volume: 20),
        [ItemType.Laser5] = new("LZ-4 Lazer", ItemCategory.Laser, 80_000, Power: 38, Cpu: 35, DamageMin: 88, DamageMax: 122, Volume: 25),
        [ItemType.Laser6] = new("LZ-5 Lazer", ItemCategory.Laser, 200_000, Power: 45, Cpu: 41, DamageMin: 100, DamageMax: 140, Volume: 30),
        [ItemType.Laser4] = new("EL-1 Eter Lazeri", ItemCategory.Laser, 600, Power: 52, Cpu: 46, DamageMin: 116,
            DamageMax: 160, Currency: Currency.Eter, Volume: 35),
        [ItemType.RocketLauncher1] = new("RA-1 Roketatar", ItemCategory.RocketLauncher, 5_000, Power: 25, Cpu: 30, ReloadMs: 3000, Volume: 15),
        [ItemType.RocketLauncher2] = new("RA-2 Roketatar", ItemCategory.RocketLauncher, 20_000, Power: 32, Cpu: 38, ReloadMs: 2700, Volume: 20),
        [ItemType.RocketLauncher4] = new("RA-3 Roketatar", ItemCategory.RocketLauncher, 60_000, Power: 39, Cpu: 46, ReloadMs: 2400, Volume: 25),
        [ItemType.RocketLauncher5] = new("RA-4 Roketatar", ItemCategory.RocketLauncher, 150_000, Power: 46, Cpu: 54, ReloadMs: 2100, Volume: 30),
        [ItemType.RocketLauncher3] = new("ER-1 Eter Roketatarı", ItemCategory.RocketLauncher, 900, Power: 53, Cpu: 62, ReloadMs: 1800,
            Currency: Currency.Eter, Volume: 40),
        [ItemType.MiningLaser1] = new("ML-1 Maden Lazeri", ItemCategory.MiningLaser, 2_500, Power: 15, Cpu: 25, Yield: 12, Volume: 10),
        [ItemType.MiningLaser2] = new("ML-2 Maden Lazeri", ItemCategory.MiningLaser, 12_000, Power: 19, Cpu: 32, Yield: 16, Volume: 15),
        [ItemType.MiningLaser3] = new("ML-3 Maden Lazeri", ItemCategory.MiningLaser, 60_000, Power: 23, Cpu: 39, Yield: 20, Volume: 20),
        [ItemType.MiningLaser4] = new("ML-4 Maden Lazeri", ItemCategory.MiningLaser, 200_000, Power: 28, Cpu: 47, Yield: 28, Volume: 25),
        [ItemType.CrystalCutter1] = new("KK-1 Kristal Kesici", ItemCategory.CrystalCutter, 30_000, Power: 20, Cpu: 32, Yield: 8, Volume: 20),
        [ItemType.CrystalCutter2] = new("KK-2 Kristal Kesici", ItemCategory.CrystalCutter, 100_000, Power: 25, Cpu: 40, Yield: 12, Volume: 25),
        [ItemType.CrystalCutter3] = new("KK-3 Kristal Kesici", ItemCategory.CrystalCutter, 300_000, Power: 30, Cpu: 48, Yield: 16, Volume: 35),
    };

    /// <summary>All items, in shop order.</summary>
    public static readonly IReadOnlyList<ItemType> All = Items.Keys.ToList();

    public static bool IsKnown(ItemType type) => Items.ContainsKey(type);

    public static ItemStats Get(ItemType type) =>
        Items.TryGetValue(type, out var stats)
            ? stats
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown item type.");

    /// <summary>The items of one kind, in shop order.</summary>
    public static IEnumerable<ItemType> In(ItemCategory category) => All.Where(type => Items[type].Category == category);
}
