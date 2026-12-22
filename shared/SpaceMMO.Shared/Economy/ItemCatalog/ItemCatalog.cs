namespace SpaceMMO.Shared.Economy;

/// <summary>Every item the shop sells. Client and server read the same table.</summary>
public static class ItemCatalog
{
    private static readonly Dictionary<ItemType, ItemStats> Items = new()
    {
        [ItemType.Laser1] = new("LZ-1 Lazer", ItemCategory.Laser, 2_000, DamageMin: 45, DamageMax: 65),
        [ItemType.Laser2] = new("LZ-2 Lazer", ItemCategory.Laser, 9_000, DamageMin: 60, DamageMax: 85),
        [ItemType.Laser3] = new("LZ-3 Lazer", ItemCategory.Laser, 30_000, DamageMin: 75, DamageMax: 105),
        [ItemType.Laser4] = new("EL-1 Eter Lazeri", ItemCategory.Laser, 600, DamageMin: 100, DamageMax: 140,
            Currency: Currency.Eter),
        [ItemType.RocketLauncher1] = new("RA-1 Roketatar", ItemCategory.RocketLauncher, 5_000, ReloadMs: 3000),
        [ItemType.RocketLauncher2] = new("RA-2 Roketatar", ItemCategory.RocketLauncher, 20_000, ReloadMs: 2400),
        [ItemType.RocketLauncher3] = new("ER-1 Eter Roketatarı", ItemCategory.RocketLauncher, 900, ReloadMs: 1800,
            Currency: Currency.Eter),
        [ItemType.MultiLauncher1] = new("ÇR-1 Çoklu Roketatar", ItemCategory.MultiLauncher, 12_000, ReloadMs: 1500, Salvo: 4),
        [ItemType.MultiLauncher2] = new("ÇR-2 Çoklu Roketatar", ItemCategory.MultiLauncher, 40_000, ReloadMs: 1200, Salvo: 6),
        [ItemType.MultiLauncher3] = new("EÇ-1 Eter Çoklu Roketatarı", ItemCategory.MultiLauncher, 1500, ReloadMs: 1000,
            Salvo: 8, Currency: Currency.Eter),
        [ItemType.MineLayer1] = new("MB-1 Mayın Bırakıcı", ItemCategory.MineLayer, 15_000, ReloadMs: 10_000),
        [ItemType.MineLayer2] = new("MB-2 Mayın Bırakıcı", ItemCategory.MineLayer, 45_000, ReloadMs: 6_000),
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
