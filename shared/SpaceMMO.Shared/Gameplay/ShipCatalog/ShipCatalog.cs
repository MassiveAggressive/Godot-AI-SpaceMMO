namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// Values of every ship type. Client and server read the same table; the server's values are the ones that count.
/// Player ships are listed bare (see <see cref="ShipStats"/>).
/// Balance notes: the starter kit (2 LZ-1, 1 KJ-1) kills a Drifter in about 10 s and a Marauder in about 35 s; a
/// Marauder needs about 90 s to kill it.
/// <para>
/// Every NPC kind also has a boss (<see cref="ShipRank.Boss"/>, a few on each map) and an uber
/// (<see cref="ShipRank.Uber"/>, only on map 4-2): the same ship made stronger and paying more (<see cref="Ranked"/>).
/// </para>
/// </summary>
public static class ShipCatalog
{
    private static readonly ShipStats Starter = new(
        Name: "Çaylak", MaxHull: 4000, MaxShield: 0, Speed: 30f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        LaserSlots: 2, GeneratorSlots: 2, Price: 0, RocketLauncherSlots: 1, MultiLauncherSlots: 1,
        MineLayerSlots: 1, ExtraSlots: 1);

    private static readonly ShipStats Lancer = new(
        Name: "Mızrak", MaxHull: 8000, MaxShield: 0, Speed: 32f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        LaserSlots: 4, GeneratorSlots: 3, Price: 10_000, RocketLauncherSlots: 1, MultiLauncherSlots: 1,
        MineLayerSlots: 1, ExtraSlots: 2);

    private static readonly ShipStats Bastion = new(
        Name: "Kale", MaxHull: 16_000, MaxShield: 0, Speed: 28f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        LaserSlots: 6, GeneratorSlots: 5, Price: 50_000, RocketLauncherSlots: 1, MultiLauncherSlots: 1,
        MineLayerSlots: 1, ExtraSlots: 3);

    /// <summary>The pet's bare hull; its real values come from <see cref="Economy.PetCatalog.Stats"/>.</summary>
    private static readonly ShipStats Pet = new(
        Name: "Pet", MaxHull: 3000, MaxShield: 0, Speed: 30f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.85f);

    private static readonly ShipStats Drifter = new(
        Name: "Drifter", MaxHull: 600, MaxShield: 300, Speed: 22f,
        LaserDamageMin: 15, LaserDamageMax: 25, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 10, CreditReward: 40);

    private static readonly ShipStats Marauder = new(
        Name: "Marauder", MaxHull: 2200, MaxShield: 1200, Speed: 26f,
        LaserDamageMin: 70, LaserDamageMax: 100, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 70f, XpReward: 50, CreditReward: 220);

    // Stronger NPCs, map tier by map tier (see the server's MapLayout): Skitter on 2, Hornet from 4, Brute from 5,
    // Warden from 6, Ravager and the rare Colossus on 7, the strongest map. Those of tier 5 and beyond hit hard.
    private static readonly ShipStats Skitter = new(
        Name: "Skitter", MaxHull: 1200, MaxShield: 600, Speed: 26f,
        LaserDamageMin: 30, LaserDamageMax: 45, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 20, CreditReward: 80);

    private static readonly ShipStats Hornet = new(
        Name: "Hornet", MaxHull: 4000, MaxShield: 3000, Speed: 34f,
        LaserDamageMin: 110, LaserDamageMax: 150, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 75f, XpReward: 100, CreditReward: 400);

    private static readonly ShipStats Brute = new(
        Name: "Brute", MaxHull: 12_000, MaxShield: 9000, Speed: 24f,
        LaserDamageMin: 240, LaserDamageMax: 320, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 75f, XpReward: 260, CreditReward: 1000, EterReward: 3);

    private static readonly ShipStats Warden = new(
        Name: "Warden", MaxHull: 24_000, MaxShield: 19_000, Speed: 26f,
        LaserDamageMin: 420, LaserDamageMax: 520, LaserRange: 48f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 80f, XpReward: 520, CreditReward: 2000, EterReward: 5);

    private static readonly ShipStats Ravager = new(
        Name: "Ravager", MaxHull: 50_000, MaxShield: 34_000, Speed: 30f,
        LaserDamageMin: 750, LaserDamageMax: 950, LaserRange: 50f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 85f, XpReward: 1100, CreditReward: 4000, EterReward: 10);

    private static readonly ShipStats Colossus = new(
        Name: "Colossus", MaxHull: 220_000, MaxShield: 150_000, Speed: 18f,
        LaserDamageMin: 1800, LaserDamageMax: 2300, LaserRange: 55f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 90f, XpReward: 4500, CreditReward: 18_000, EterReward: 40);

    /// <summary>A boss's type is its kind's + this; an uber's + <see cref="UberOffset"/>.</summary>
    public const int BossOffset = 20;
    public const int UberOffset = 40;
    /// <summary>A boss is this many times as strong as its kind and pays as many times as much; an uber twice that.</summary>
    public const int BossFactor = 4;

    /// <summary>The ordinary NPC kinds, weakest first.</summary>
    public static readonly IReadOnlyList<ShipType> NpcKinds =
    [
        ShipType.Drifter, ShipType.Skitter, ShipType.Marauder, ShipType.Hornet, ShipType.Brute, ShipType.Warden,
        ShipType.Ravager, ShipType.Colossus,
    ];

    private static readonly Dictionary<ShipType, ShipStats> RankedStats = NpcKinds
        .SelectMany(kind => new[] { (Of(kind, ShipRank.Boss), Scale(kind, ShipRank.Boss)), (Of(kind, ShipRank.Uber), Scale(kind, ShipRank.Uber)) })
        .ToDictionary(pair => pair.Item1, pair => pair.Item2);

    /// <summary>Whether <paramref name="type"/> is an ordinary NPC, a boss or an uber.</summary>
    public static ShipRank RankOf(ShipType type) => (int)type switch
    {
        >= (int)ShipType.UberDrifter and <= (int)ShipType.UberColossus => ShipRank.Uber,
        >= (int)ShipType.BossDrifter and <= (int)ShipType.BossColossus => ShipRank.Boss,
        _ => ShipRank.Normal,
    };

    /// <summary>The ordinary kind of a boss or an uber (any other type is its own kind).</summary>
    public static ShipType KindOf(ShipType type) => RankOf(type) switch
    {
        ShipRank.Boss => (ShipType)((int)type - BossOffset),
        ShipRank.Uber => (ShipType)((int)type - UberOffset),
        _ => type,
    };

    /// <summary>The boss or uber of an ordinary kind (<see cref="ShipRank.Normal"/>: the kind itself).</summary>
    public static ShipType Of(ShipType kind, ShipRank rank) => rank switch
    {
        ShipRank.Boss => (ShipType)((int)kind + BossOffset),
        ShipRank.Uber => (ShipType)((int)kind + UberOffset),
        _ => kind,
    };

    /// <summary>
    /// A boss or an uber of <paramref name="kind"/>: a boss has 4 times the hull and shield, hits 4 times as hard
    /// and pays 4 times as much; an uber 8 times all of it, and always attacks.
    /// </summary>
    private static ShipStats Scale(ShipType kind, ShipRank rank)
    {
        var stats = Get(kind);
        var (body, hit, pay, name) = rank == ShipRank.Uber ? (BossFactor * 2, BossFactor * 2f, BossFactor * 2, "Uber") : (BossFactor, BossFactor, BossFactor, "Boss");
        return stats with
        {
            Name = $"{name} {stats.Name}",
            MaxHull = stats.MaxHull * body,
            MaxShield = stats.MaxShield * body,
            LaserDamageMin = (int)(stats.LaserDamageMin * hit),
            LaserDamageMax = (int)(stats.LaserDamageMax * hit),
            Aggressive = stats.Aggressive || rank == ShipRank.Uber,
            AggroRadius = Math.Max(stats.AggroRadius, 70f) + 10f,
            XpReward = stats.XpReward * pay,
            CreditReward = stats.CreditReward * pay,
            EterReward = Math.Max(stats.EterReward, 1) * pay,
        };
    }

    /// <summary>Ships a player can own, in shop order.</summary>
    public static readonly IReadOnlyList<ShipType> PlayerShips = [ShipType.Starter, ShipType.Lancer, ShipType.Bastion];

    public static ShipStats Get(ShipType type) => type switch
    {
        ShipType.Starter => Starter,
        ShipType.Lancer => Lancer,
        ShipType.Bastion => Bastion,
        ShipType.Pet => Pet,
        ShipType.Drifter => Drifter,
        ShipType.Marauder => Marauder,
        ShipType.Skitter => Skitter,
        ShipType.Hornet => Hornet,
        ShipType.Brute => Brute,
        ShipType.Warden => Warden,
        ShipType.Ravager => Ravager,
        ShipType.Colossus => Colossus,
        _ when RankedStats is not null && RankedStats.TryGetValue(type, out var ranked) => ranked,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ship type."),
    };

    public static bool IsKnown(ShipType type) =>
        IsPlayerShip(type) || type == ShipType.Pet || type is >= ShipType.Drifter and <= ShipType.Colossus || RankOf(type) != ShipRank.Normal;

    public static bool IsPlayerShip(ShipType type) => type is ShipType.Starter or ShipType.Lancer or ShipType.Bastion;
}
