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

    // Stronger NPCs, map tier by map tier (see the server's MapLayout): Skitter on 2, Hornet from 4, Brute from 5,
    // Warden from 6, Ravager and the rare Colossus on 7, the strongest map.
    private static readonly ShipStats Skitter = new(
        Name: "Skitter", MaxHull: 1200, MaxShield: 600, Speed: 26f,
        LaserDamageMin: 30, LaserDamageMax: 45, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 20, CreditReward: 80);

    private static readonly ShipStats Hornet = new(
        Name: "Hornet", MaxHull: 4000, MaxShield: 3000, Speed: 34f,
        LaserDamageMin: 110, LaserDamageMax: 150, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 75f, XpReward: 100, CreditReward: 400);

    private static readonly ShipStats Brute = new(
        Name: "Brute", MaxHull: 8000, MaxShield: 6000, Speed: 24f,
        LaserDamageMin: 180, LaserDamageMax: 240, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 75f, XpReward: 200, CreditReward: 800, EterReward: 2);

    private static readonly ShipStats Warden = new(
        Name: "Warden", MaxHull: 15_000, MaxShield: 12_000, Speed: 26f,
        LaserDamageMin: 300, LaserDamageMax: 380, LaserRange: 48f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 80f, XpReward: 400, CreditReward: 1500, EterReward: 4);

    private static readonly ShipStats Ravager = new(
        Name: "Ravager", MaxHull: 30_000, MaxShield: 20_000, Speed: 30f,
        LaserDamageMin: 500, LaserDamageMax: 650, LaserRange: 50f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 85f, XpReward: 800, CreditReward: 3000, EterReward: 8);

    private static readonly ShipStats Colossus = new(
        Name: "Colossus", MaxHull: 120_000, MaxShield: 80_000, Speed: 18f,
        LaserDamageMin: 1200, LaserDamageMax: 1600, LaserRange: 55f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 90f, XpReward: 3000, CreditReward: 12_000, EterReward: 30);

    /// <summary>Ships a player can own, in shop order.</summary>
    public static readonly IReadOnlyList<ShipType> PlayerShips = [ShipType.Starter, ShipType.Lancer, ShipType.Bastion];

    public static ShipStats Get(ShipType type) => type switch
    {
        ShipType.Starter => Starter,
        ShipType.Lancer => Lancer,
        ShipType.Bastion => Bastion,
        ShipType.Drifter => Drifter,
        ShipType.Marauder => Marauder,
        ShipType.Skitter => Skitter,
        ShipType.Hornet => Hornet,
        ShipType.Brute => Brute,
        ShipType.Warden => Warden,
        ShipType.Ravager => Ravager,
        ShipType.Colossus => Colossus,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ship type."),
    };

    public static bool IsKnown(ShipType type) => IsPlayerShip(type) || type is >= ShipType.Drifter and <= ShipType.Colossus;

    public static bool IsPlayerShip(ShipType type) => type is ShipType.Starter or ShipType.Lancer or ShipType.Bastion;
}
