namespace SpaceMMO.Shared.Economy;

/// <summary>Every ammunition type. Client and server read the same table.</summary>
public static class AmmoCatalog
{
    private static readonly AmmoStats Standard = new("Standart", "1", 1f, 0);
    private static readonly AmmoStats Dense = new("Yoğun", "2", 2f, 2);
    private static readonly AmmoStats Plasma = new("Plazma", "3", 3f, 5);

    /// <summary>All types, in the order of their keys.</summary>
    public static readonly IReadOnlyList<AmmoType> All = [AmmoType.Standard, AmmoType.Dense, AmmoType.Plasma];

    public static bool IsKnown(AmmoType type) => type is AmmoType.Standard or AmmoType.Dense or AmmoType.Plasma;

    public static AmmoStats Get(AmmoType type) => type switch
    {
        AmmoType.Standard => Standard,
        AmmoType.Dense => Dense,
        AmmoType.Plasma => Plasma,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ammo type."),
    };
}
