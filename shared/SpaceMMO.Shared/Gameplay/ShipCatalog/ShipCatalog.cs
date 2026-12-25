namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// Values of every ship type. Client and server read the same table; the server's values are the ones that count.
/// Player ships are listed with their own hull, shield and speed and without weapons (see <see cref="ShipStats"/>).
/// Balance notes: the starter ship with 2 LZ-1 kills an Ikarus in about 10 s and a Spartakus in about 50 s. Shields and
/// speeds are about those of the ships half fitted when generators still gave them. A ship's power and CPU
/// (<see cref="Economy.Fitting"/>) feed its slots full of the lasers of its own class (Mızrak LZ-2, Kale LZ-3 … Amiral
/// EL-1) with little to spare: of stronger ones it feeds fewer, and launchers want more CPU than a warship full of
/// them has. Mining ships have CPU for the tools and little power for weapons. The weak ships (Çaylak, Mızrak, Köstebek)
/// take neither drones nor a pet (<see cref="ShipStats.DroneBays"/>); for now the others all take as many.
/// <para>
/// Every NPC kind also has a boss (<see cref="ShipRank.Boss"/>, a few on each map) and an uber
/// (<see cref="ShipRank.Uber"/>, only on map 4-5): the same ship made stronger and paying more (<see cref="Ranked"/>).
/// </para>
/// </summary>
public static class ShipCatalog
{
    private static readonly ShipStats Starter = new(
        Name: "Çaylak", MaxHull: 4000, MaxShield: 3000, Speed: 38f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 3, Power: 100, Cpu: 100, Price: 0, Cargo: 500, XpReward: 1250);

    private static readonly ShipStats Lancer = new(
        Name: "Mızrak", MaxHull: 8000, MaxShield: 6000, Speed: 43f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 5, Power: 150, Cpu: 150, Price: 10_000, Cargo: 800, XpReward: 3000);

    private static readonly ShipStats Bastion = new(
        Name: "Kale", MaxHull: 16_000, MaxShield: 10_000, Speed: 39f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 7, Power: 250, Cpu: 250, Price: 50_000, Cargo: 1200, XpReward: 7500, DroneBays: Economy.HangarRules.MaxDronesPerShip, PetBay: true);

    private static readonly ShipStats Falcon = new(
        Name: "Şahin", MaxHull: 24_000, MaxShield: 16_000, Speed: 46f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 9, Power: 380, Cpu: 375, Price: 150_000, Cargo: 1400, XpReward: 16_000, DroneBays: Economy.HangarRules.MaxDronesPerShip, PetBay: true);

    private static readonly ShipStats Titan = new(
        Name: "Titan", MaxHull: 40_000, MaxShield: 28_000, Speed: 40f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 11, Power: 540, Cpu: 530, Price: 400_000, Cargo: 1800, XpReward: 22_000, DroneBays: Economy.HangarRules.MaxDronesPerShip, PetBay: true);

    private static readonly ShipStats Admiral = new(
        Name: "Amiral", MaxHull: 60_000, MaxShield: 40_000, Speed: 36f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 13, Power: 720, Cpu: 700, Price: 1_000_000, Cargo: 2400, XpReward: 30_000, DroneBays: Economy.HangarRules.MaxDronesPerShip, PetBay: true);

    // The mining line: slow, with the biggest holds by far, and tools that bring 3.5 times as much: even the smallest,
    // with 4 slots, mines more than the 13 slots of an Admiral.
    private static readonly ShipStats Mole = new(
        Name: "Köstebek", MaxHull: 7000, MaxShield: 4500, Speed: 36f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 4, Power: 90, Cpu: 145, Price: 15_000, Cargo: 8000, XpReward: 2500, MiningBonus: 2.5f);

    private static readonly ShipStats Mule = new(
        Name: "Katır", MaxHull: 18_000, MaxShield: 11_000, Speed: 34f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 6, Power: 160, Cpu: 260, Price: 100_000, Cargo: 22_000, XpReward: 7500, MiningBonus: 2.5f, DroneBays: Economy.HangarRules.MaxDronesPerShip, PetBay: true);

    private static readonly ShipStats Mammoth = new(
        Name: "Mamut", MaxHull: 45_000, MaxShield: 28_000, Speed: 32f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 45f, FireIntervalMs: 1000, HitChance: 0.85f,
        WeaponSlots: 9, Power: 290, Cpu: 460, Price: 500_000, Cargo: 50_000, XpReward: 20_000, MiningBonus: 2.5f, DroneBays: Economy.HangarRules.MaxDronesPerShip, PetBay: true);

    /// <summary>The pet's bare hull; its real values come from <see cref="Economy.PetCatalog.Stats"/>.</summary>
    private static readonly ShipStats Pet = new(
        Name: "Pet", MaxHull: 3000, MaxShield: 0, Speed: 30f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.85f, XpReward: 1250);

    // NPCs, weakest first (see the server's MapLayout for where each lives). Placeholder values, to be balanced:
    // Ikarus and Hermes are the passive prey of the first maps; Atalanta, Atlas and Athena are slow and heavy; Attila,
    // Fenrir and Kybele fast; Korybant is a huge, nearly still hull that never fires and pays a fortune. Their laser
    // range is short (24-42 m, the weak and the fast ones closest), so they come in close around their target.
    private static readonly ShipStats Ikarus = new(
        Name: "Ikarus", MaxHull: 700, MaxShield: 250, Speed: 24f,
        LaserDamageMin: 12, LaserDamageMax: 20, LaserRange: 24f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 600, CreditReward: 2250);

    private static readonly ShipStats Hermes = new(
        Name: "Hermes", MaxHull: 1500, MaxShield: 900, Speed: 30f,
        LaserDamageMin: 35, LaserDamageMax: 50, LaserRange: 26f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 1250, CreditReward: 5000);

    private static readonly ShipStats Spartakus = new(
        Name: "Spartakus", MaxHull: 3200, MaxShield: 1800, Speed: 28f,
        LaserDamageMin: 90, LaserDamageMax: 120, LaserRange: 28f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 70f, XpReward: 3000, CreditReward: 13_000, EterReward: 50);

    private static readonly ShipStats Atalanta = new(
        Name: "Atalanta", MaxHull: 9000, MaxShield: 5500, Speed: 16f,
        LaserDamageMin: 170, LaserDamageMax: 230, LaserRange: 32f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 70f, XpReward: 7500, CreditReward: 32_500, EterReward: 100);

    private static readonly ShipStats Atlas = new(
        Name: "Atlas", MaxHull: 45_000, MaxShield: 38_000, Speed: 14f,
        LaserDamageMin: 520, LaserDamageMax: 680, LaserRange: 38f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 80f, XpReward: 35_000, CreditReward: 275_000, EterReward: 400);

    private static readonly ShipStats Attila = new(
        Name: "Attila", MaxHull: 14_000, MaxShield: 22_000, Speed: 32f,
        LaserDamageMin: 380, LaserDamageMax: 500, LaserRange: 32f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 80f, XpReward: 16_000, CreditReward: 75_000, EterReward: 200);

    private static readonly ShipStats Athena = new(
        Name: "Athena", MaxHull: 85_000, MaxShield: 80_000, Speed: 12f,
        LaserDamageMin: 1100, LaserDamageMax: 1400, LaserRange: 40f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 85f, XpReward: 75_000, CreditReward: 550_000, EterReward: 750);

    private static readonly ShipStats Leonidas = new(
        Name: "Leonidas", MaxHull: 130_000, MaxShield: 90_000, Speed: 24f,
        LaserDamageMin: 1400, LaserDamageMax: 1700, LaserRange: 36f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 85f, XpReward: 140_000, CreditReward: 1_000_000, EterReward: 1250);

    private static readonly ShipStats Fenrir = new(
        Name: "Fenrir", MaxHull: 26_000, MaxShield: 20_000, Speed: 33f,
        LaserDamageMin: 450, LaserDamageMax: 600, LaserRange: 30f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 80f, XpReward: 30_000, CreditReward: 120_000, EterReward: 300);

    private static readonly ShipStats Ymir = new(
        Name: "Ymir", MaxHull: 180_000, MaxShield: 140_000, Speed: 22f,
        LaserDamageMin: 1800, LaserDamageMax: 2300, LaserRange: 42f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 90f, XpReward: 250_000, CreditReward: 1_800_000, EterReward: 2250);

    private static readonly ShipStats Kybele = new(
        Name: "Kybele", MaxHull: 22_000, MaxShield: 18_000, Speed: 40f,
        LaserDamageMin: 520, LaserDamageMax: 680, LaserRange: 26f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 85f, XpReward: 30_000, CreditReward: 120_000, EterReward: 300);

    private static readonly ShipStats Korybant = new(
        Name: "Korybant", MaxHull: 700_000, MaxShield: 500_000, Speed: 3f,
        LaserDamageMin: 0, LaserDamageMax: 0, LaserRange: 30f, FireIntervalMs: 1000, HitChance: 0.7f,
        Aggressive: false, XpReward: 1_500_000, CreditReward: 3_000_000, EterReward: 7500);

    private static readonly ShipStats Maya = new(
        Name: "Maya", MaxHull: 9500, MaxShield: 6000, Speed: 27f,
        LaserDamageMin: 180, LaserDamageMax: 240, LaserRange: 30f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 75f, XpReward: 8000, CreditReward: 35_000, EterReward: 150);

    // Pirates, only on the pirate maps: stronger than anything before them. Korsar is a fast raider,
    // Turgut a gunship, Barbaros the flagship. They have no bosses or ubers.
    private static readonly ShipStats Korsar = new(
        Name: "Korsar", MaxHull: 40_000, MaxShield: 30_000, Speed: 38f,
        LaserDamageMin: 700, LaserDamageMax: 900, LaserRange: 30f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 90f, XpReward: 45_000, CreditReward: 200_000, EterReward: 450);

    private static readonly ShipStats Turgut = new(
        Name: "Turgut", MaxHull: 90_000, MaxShield: 70_000, Speed: 26f,
        LaserDamageMin: 1300, LaserDamageMax: 1600, LaserRange: 36f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 90f, XpReward: 100_000, CreditReward: 600_000, EterReward: 900);

    private static readonly ShipStats Barbaros = new(
        Name: "Barbaros", MaxHull: 260_000, MaxShield: 200_000, Speed: 20f,
        LaserDamageMin: 2400, LaserDamageMax: 3000, LaserRange: 42f, FireIntervalMs: 1000, HitChance: 0.8f,
        Aggressive: true, AggroRadius: 95f, XpReward: 350_000, CreditReward: 2_500_000, EterReward: 3000);

    /// <summary>A boss's type is its kind's + this; an uber's + <see cref="UberOffset"/>.</summary>
    public const int BossOffset = 20;
    public const int UberOffset = 40;
    /// <summary>A boss is this many times as strong as its kind and pays as many times as much; an uber twice that.</summary>
    public const int BossFactor = 4;

    /// <summary>The ordinary NPC kinds, weakest first.</summary>
    public static readonly IReadOnlyList<ShipType> NpcKinds =
    [
        ShipType.Ikarus, ShipType.Hermes, ShipType.Spartakus, ShipType.Atalanta, ShipType.Maya, ShipType.Attila,
        ShipType.Fenrir, ShipType.Kybele, ShipType.Atlas, ShipType.Athena, ShipType.Leonidas, ShipType.Ymir,
        ShipType.Korybant,
    ];

    /// <summary>The pirates, weakest first: only on the pirate maps, with no bosses or ubers.</summary>
    public static readonly IReadOnlyList<ShipType> PirateKinds = [ShipType.Korsar, ShipType.Turgut, ShipType.Barbaros];

    private static readonly Dictionary<ShipType, ShipStats> RankedStats = NpcKinds
        .SelectMany(kind => new[] { (Of(kind, ShipRank.Boss), Scale(kind, ShipRank.Boss)), (Of(kind, ShipRank.Uber), Scale(kind, ShipRank.Uber)) })
        .ToDictionary(pair => pair.Item1, pair => pair.Item2);

    /// <summary>Whether <paramref name="type"/> is an ordinary NPC, a boss or an uber.</summary>
    public static ShipRank RankOf(ShipType type) => (int)type switch
    {
        >= (int)ShipType.UberIkarus and <= (int)ShipType.UberMaya => ShipRank.Uber,
        >= (int)ShipType.BossIkarus and <= (int)ShipType.BossMaya => ShipRank.Boss,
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
            EterReward = Math.Max(stats.EterReward, 50) * pay,
        };
    }

    /// <summary>Ships a player can own, in shop order.</summary>
    public static readonly IReadOnlyList<ShipType> PlayerShips = [ShipType.Starter, ShipType.Lancer, ShipType.Bastion, ShipType.Falcon, ShipType.Titan, ShipType.Admiral,
        ShipType.Mole, ShipType.Mule, ShipType.Mammoth];

    public static ShipStats Get(ShipType type) => type switch
    {
        ShipType.Starter => Starter,
        ShipType.Lancer => Lancer,
        ShipType.Bastion => Bastion,
        ShipType.Falcon => Falcon,
        ShipType.Titan => Titan,
        ShipType.Admiral => Admiral,
        ShipType.Mole => Mole,
        ShipType.Mule => Mule,
        ShipType.Mammoth => Mammoth,
        ShipType.Pet => Pet,
        ShipType.Ikarus => Ikarus,
        ShipType.Hermes => Hermes,
        ShipType.Spartakus => Spartakus,
        ShipType.Atalanta => Atalanta,
        ShipType.Atlas => Atlas,
        ShipType.Attila => Attila,
        ShipType.Athena => Athena,
        ShipType.Leonidas => Leonidas,
        ShipType.Fenrir => Fenrir,
        ShipType.Ymir => Ymir,
        ShipType.Kybele => Kybele,
        ShipType.Korybant => Korybant,
        ShipType.Maya => Maya,
        ShipType.Korsar => Korsar,
        ShipType.Turgut => Turgut,
        ShipType.Barbaros => Barbaros,
        _ when RankedStats is not null && RankedStats.TryGetValue(type, out var ranked) => ranked,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ship type."),
    };

    public static bool IsKnown(ShipType type) =>
        IsPlayerShip(type) || type == ShipType.Pet || type is >= ShipType.Ikarus and <= ShipType.Barbaros || RankOf(type) != ShipRank.Normal;

    /// <summary>A pirate (Korsar, Turgut, Barbaros): found only on the pirate maps.</summary>
    public static bool IsPirate(ShipType type) => type is ShipType.Korsar or ShipType.Turgut or ShipType.Barbaros;

    public static bool IsPlayerShip(ShipType type) => type is >= ShipType.Starter and <= ShipType.Admiral or >= ShipType.Mole and <= ShipType.Mammoth;
}
