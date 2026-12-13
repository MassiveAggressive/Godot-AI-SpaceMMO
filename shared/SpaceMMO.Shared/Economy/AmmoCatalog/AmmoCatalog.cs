namespace SpaceMMO.Shared.Economy;

/// <summary>Every ammunition type: laser ammunition and rockets. Client and server read the same table.</summary>
public static class AmmoCatalog
{
    private static readonly Dictionary<AmmoType, AmmoStats> Types = new()
    {
        [AmmoType.Standard] = new("Standart", "1", 1f, 0),
        [AmmoType.Dense] = new("Yoğun", "2", 2f, 2),
        [AmmoType.Plasma] = new("Plazma", "3", 3f, 5),
        [AmmoType.Rocket1] = new("R-1 Roket", "R1", 1f, 10, AmmoKind.Rocket, Damage: 250),
        [AmmoType.Rocket2] = new("R-2 Roket", "R2", 1f, 25, AmmoKind.Rocket, Damage: 450),
        [AmmoType.Rocket3] = new("R-3 Roket", "R3", 1f, 50, AmmoKind.Rocket, Damage: 700),
    };

    /// <summary>All types: laser ammunition in the order of their keys, then the rockets.</summary>
    public static readonly IReadOnlyList<AmmoType> All = Types.Keys.ToList();

    /// <summary>Laser ammunition, in the order of their keys.</summary>
    public static readonly IReadOnlyList<AmmoType> Lasers = All.Where(type => !Types[type].IsRocket).ToList();

    /// <summary>Rockets, weakest first.</summary>
    public static readonly IReadOnlyList<AmmoType> Rockets = All.Where(type => Types[type].IsRocket).ToList();

    public static bool IsKnown(AmmoType type) => Types.ContainsKey(type);

    public static bool IsRocket(AmmoType type) => Types.TryGetValue(type, out var stats) && stats.IsRocket;

    public static AmmoStats Get(AmmoType type) =>
        Types.TryGetValue(type, out var stats)
            ? stats
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ammo type.");
}
