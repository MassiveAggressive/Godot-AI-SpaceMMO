namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every drone the shop sells. Drones belong to the pilot, not to a ship: they fly in formation around whichever ship
/// is active, and what is fitted to them (lasers) counts for that ship. Client and
/// server read the same table.
/// </summary>
public static class DroneCatalog
{
    private static readonly DroneStats Spark = new("Kıvılcım", Slots: 1, Price: 20_000, Volume: 40);
    private static readonly DroneStats Sentinel = new("Nöbetçi", Slots: 2, Price: 75_000, Volume: 70);
    private static readonly DroneStats Guardian = new("Muhafız", Slots: 3, Price: 250_000, Volume: 100);

    /// <summary>All kinds, in shop order.</summary>
    public static readonly IReadOnlyList<DroneType> All = [DroneType.Spark, DroneType.Sentinel, DroneType.Guardian];

    public static bool IsKnown(DroneType type) => type is DroneType.Spark or DroneType.Sentinel or DroneType.Guardian;

    public static DroneStats Get(DroneType type) => type switch
    {
        DroneType.Spark => Spark,
        DroneType.Sentinel => Sentinel,
        DroneType.Guardian => Guardian,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown drone type."),
    };

    /// <summary>Whether an item of <paramref name="category"/> can be fitted to a drone (only lasers).</summary>
    public static bool Carries(ItemCategory category) => category == ItemCategory.Laser;
}
