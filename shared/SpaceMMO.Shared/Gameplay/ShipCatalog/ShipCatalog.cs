namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// Stats of every ship type. Client and server read the same table; the server's values are the ones that count.
/// Balance notes: the starter kills a Drifter in about 10 s and a Marauder in about 35 s; a Marauder needs about
/// 90 s to kill a starter.
/// </summary>
public static class ShipCatalog
{
    private static readonly ShipStats Starter = new(
        Name: "Starter", MaxHull: 4000, MaxShield: 2000, Speed: 30f,
        LaserDamageMin: 90, LaserDamageMax: 130, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f);

    private static readonly ShipStats Drifter = new(
        Name: "Drifter", MaxHull: 600, MaxShield: 300, Speed: 22f,
        LaserDamageMin: 15, LaserDamageMax: 25, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 10, CreditReward: 40);

    private static readonly ShipStats Marauder = new(
        Name: "Marauder", MaxHull: 2200, MaxShield: 1200, Speed: 26f,
        LaserDamageMin: 70, LaserDamageMax: 100, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 70f, XpReward: 50, CreditReward: 220);

    public static ShipStats Get(ShipType type) => type switch
    {
        ShipType.Starter => Starter,
        ShipType.Drifter => Drifter,
        ShipType.Marauder => Marauder,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ship type."),
    };

    public static bool IsKnown(ShipType type) => type is ShipType.Starter or ShipType.Drifter or ShipType.Marauder;
}
