namespace SpaceMMO.Shared.Economy;

/// <summary>Every item the shop sells. Client and server read the same table.</summary>
public static class ItemCatalog
{
    private static readonly Dictionary<ItemType, ItemStats> Items = new()
    {
        [ItemType.Laser1] = new("LZ-1 Lazer", ItemCategory.Laser, 2_000, DamageMin: 45, DamageMax: 65),
        [ItemType.Laser2] = new("LZ-2 Lazer", ItemCategory.Laser, 9_000, DamageMin: 60, DamageMax: 85),
        [ItemType.Laser3] = new("LZ-3 Lazer", ItemCategory.Laser, 30_000, DamageMin: 75, DamageMax: 105),
        [ItemType.Shield1] = new("KJ-1 Kalkan Jeneratörü", ItemCategory.Shield, 2_000, Shield: 2000),
        [ItemType.Shield2] = new("KJ-2 Kalkan Jeneratörü", ItemCategory.Shield, 9_000, Shield: 3000),
        [ItemType.Shield3] = new("KJ-3 Kalkan Jeneratörü", ItemCategory.Shield, 30_000, Shield: 4000),
        [ItemType.Engine1] = new("MT-1 Motor", ItemCategory.Engine, 3_000, Speed: 2f),
        [ItemType.Engine2] = new("MT-2 Motor", ItemCategory.Engine, 12_000, Speed: 4f),
    };

    /// <summary>All items, in shop order.</summary>
    public static readonly IReadOnlyList<ItemType> All = Items.Keys.ToList();

    public static bool IsKnown(ItemType type) => Items.ContainsKey(type);

    public static ItemStats Get(ItemType type) =>
        Items.TryGetValue(type, out var stats)
            ? stats
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown item type.");
}
