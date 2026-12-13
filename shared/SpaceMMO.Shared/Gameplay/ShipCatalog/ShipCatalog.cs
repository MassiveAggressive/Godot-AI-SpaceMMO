namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// Values of every ship type. Client and server read the same table; the server's values are the ones that count.
/// Player ships are listed bare (see <see cref="ShipStats"/>).
/// Balance notes: the starter kit (2 LZ-1, 1 KJ-1) kills a Drifter in about 10 s and a Marauder in about 35 s; a
/// Marauder needs about 90 s to kill it.
/// </summary>
public static class ShipCatalog
{
    private static readonly ShipStats Starter = new(
        Name: "Çaylak", MaxHull: 4000, MaxShield: 0, Speed: 30f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        LaserSlots: 2, GeneratorSlots: 2, Price: 0, RocketLauncherSlots: 1, MultiLauncherSlots: 1);

    private static readonly ShipStats Lancer = new(
        Name: "Mızrak", MaxHull: 8000, MaxShield: 0, Speed: 32f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        LaserSlots: 4, GeneratorSlots: 3, Price: 10_000, RocketLauncherSlots: 1, MultiLauncherSlots: 1);

    private static readonly ShipStats Bastion = new(
        Name: "Kale", MaxHull: 16_000, MaxShield: 0, Speed: 28f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        LaserSlots: 6, GeneratorSlots: 5, Price: 50_000, RocketLauncherSlots: 1, MultiLauncherSlots: 1);

    private static readonly ShipStats Drifter = new(
        Name: "Drifter", MaxHull: 600, MaxShield: 300, Speed: 22f,
        LaserDamageMin: 15, LaserDamageMax: 25, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 10, CreditReward: 40);

    private static readonly ShipStats Marauder = new(
        Name: "Marauder", MaxHull: 2200, MaxShield: 1200, Speed: 26f,
        LaserDamageMin: 70, LaserDamageMax: 100, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 70f, XpReward: 50, CreditReward: 220);

    /// <summary>Ships a player can own, in shop order.</summary>
    public static readonly IReadOnlyList<ShipType> PlayerShips = [ShipType.Starter, ShipType.Lancer, ShipType.Bastion];

    public static ShipStats Get(ShipType type) => type switch
    {
        ShipType.Starter => Starter,
        ShipType.Lancer => Lancer,
        ShipType.Bastion => Bastion,
        ShipType.Drifter => Drifter,
        ShipType.Marauder => Marauder,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ship type."),
    };

    public static bool IsKnown(ShipType type) =>
        type is ShipType.Starter or ShipType.Lancer or ShipType.Bastion or ShipType.Drifter or ShipType.Marauder;

    public static bool IsPlayerShip(ShipType type) => type is ShipType.Starter or ShipType.Lancer or ShipType.Bastion;
}
