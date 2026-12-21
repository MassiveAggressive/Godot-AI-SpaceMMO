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
        [ItemType.Teleporter] = new("IŞ-1 Işınlayıcı", ItemCategory.Extra, 20_000, ReloadMs: 0),
        [ItemType.Shield1] = new("KJ-1 Kalkan Jeneratörü", ItemCategory.Shield, 2_000, Shield: 2000, Absorb: 0.6f),
        [ItemType.Shield2] = new("KJ-2 Kalkan Jeneratörü", ItemCategory.Shield, 9_000, Shield: 3000, Absorb: 0.7f),
        [ItemType.Shield3] = new("KJ-3 Kalkan Jeneratörü", ItemCategory.Shield, 30_000, Shield: 4000, Absorb: 0.8f),
        [ItemType.Shield4] = new("EK-1 Eter Kalkanı", ItemCategory.Shield, 600, Shield: 6000, Currency: Currency.Eter, Absorb: 0.9f),
        [ItemType.Engine1] = new("HJ-1 Hız Jeneratörü", ItemCategory.Engine, 3_000, Speed: 2f),
        [ItemType.Engine2] = new("HJ-2 Hız Jeneratörü", ItemCategory.Engine, 12_000, Speed: 3f),
        [ItemType.Engine3] = new("EH-1 Eter Hız Jeneratörü", ItemCategory.Engine, 500, Speed: 5f, Currency: Currency.Eter),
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
