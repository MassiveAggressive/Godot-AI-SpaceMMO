using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Progression;

/// <summary>
/// Skills and every number of theirs (thresholds and what a deed is worth), to be balanced here. A skill rises on its
/// own, by use, from 0 to <see cref="MaxLevel"/> as its XP passes the thresholds (<see cref="XpFor"/>) and never drops.
/// What a level opens is in <see cref="Requirements"/>, what it improves in <see cref="SkillBonuses"/>; who earns what is decided by the zone server.
/// </summary>
public static class SkillCatalog
{
    public const int MaxLevel = 5;

    /// <summary>XP in all for levels 1..5 of a skill of difficulty 1.</summary>
    private static readonly double[] Thresholds = [250, 1_500, 12_000, 75_000, 400_000];

    /// <summary>
    /// Damage: the share of its target's whole health (hull and shield) a weapon took, times the target's XP value
    /// (<see cref="ShipStats.XpReward"/>), times this goes to the weapon's skill.
    /// </summary>
    public const double DamageShare = 0.01;
    /// <summary>A hit taken: the attacker's XP value, times the share of the hit the shield took, times this goes to the shield.</summary>
    public const double ShieldShare = 0.001;
    /// <summary>Flying this far (m) in a fight is worth the map's tier to the engine.</summary>
    public const float EngineMeters = 300f;
    /// <summary>A fight lasts this long (ms) after the last attack made or taken.</summary>
    public const int FightMs = 10_000;
    /// <summary>A jump through a gate, and how many of the same gate count within an hour.</summary>
    public const double JumpXp = 5;
    public const int JumpsPerHour = 6;
    /// <summary>What a mined unit is worth to the mining skills.</summary>
    public static double MiningXp(MaterialType material) => material switch
    {
        MaterialType.Iron => 0.12,
        MaterialType.Copper => 0.16,
        MaterialType.Nickel => 0.25,
        MaterialType.Gold => 0.5,
        MaterialType.Platinum => 0.8,
        MaterialType.Rhodium => 2,
        MaterialType.Quartz => 0.6,
        MaterialType.Amethyst => 1.2,
        MaterialType.Iridium => 3,
        _ => 0,
    };
    /// <summary>The ship flown gets this share of all other skill XP earned.</summary>
    public const double ShipShare = 0.5;
    /// <summary>A target past this share of the laser range is far (the marksman's hits).</summary>
    public const float FarShare = 0.7f;
    /// <summary>One player is worth at most this many of its kills within an hour (two accounts shooting each other).</summary>
    public const double PlayerKillsPerHour = 3;

    private static readonly Dictionary<SkillType, SkillStats> Skills = new()
    {
        [SkillType.Laser] = new("Lazer", SkillGroup.Weapons, SkillKind.Main, SkillLine.Open, 1,
            "Lazerlerinin verdiği hasar."),
        [SkillType.FireControl] = Support("Atış Kontrolü", SkillGroup.Weapons, SkillLine.Open,
            "Hareket eden hedeflere isabet eden lazerler."),
        [SkillType.Marksman] = Support("Keskin Nişancı", SkillGroup.Weapons, SkillLine.Open,
            $"Lazer menzilinin %{(int)Math.Round(FarShare * 100)}'inden uzaktaki hedeflere isabet eden lazerler."),
        [SkillType.Launcher] = new("Roketatar", SkillGroup.Weapons, SkillKind.Main, SkillLine.Launchers, 1,
            "Roketlerinin verdiği hasar."),
        [SkillType.Guidance] = Support("Güdüm", SkillGroup.Weapons, SkillLine.Launchers, "Hedefine çarpan roketler."),
        [SkillType.QuickLoading] = Support("Hızlı Dolum", SkillGroup.Weapons, SkillLine.Launchers, "Atılan her roket, ıskalasa da."),
        [SkillType.Shield] = new("Kalkan", SkillGroup.Defence, SkillKind.Main, SkillLine.Open, 1,
            "Kalkanının emdiği hasar."),
        [SkillType.ShieldManagement] = Support("Kalkan Yönetimi", SkillGroup.Defence, SkillLine.Open,
            "Savaşta kaybedilen kalkanın kendiliğinden yenilenmesi."),
        [SkillType.HullStrength] = Support("Gövde Dayanımı", SkillGroup.Defence, SkillLine.Open, "Saldırılarda gövdeye gelen hasar."),
        [SkillType.Engine] = new("Motor", SkillGroup.Navigation, SkillKind.Main, SkillLine.Open, 1,
            "Savaştayken uçulan mesafe."),
        [SkillType.Navigation] = new("Navigasyon", SkillGroup.Navigation, SkillKind.Main, SkillLine.Open, 1,
            $"Kapı atlayışları (aynı kapı saatte en fazla {JumpsPerHour} kez sayılır)."),
        [SkillType.DroneControl] = new("Dron Kontrolü", SkillGroup.Drones, SkillKind.Main, SkillLine.Drones, 1,
            "Dronlarındaki silahların verdiği hasar."),
        [SkillType.PetControl] = new("Pet Kontrolü", SkillGroup.Pet, SkillKind.Main, SkillLine.Pet, 1,
            "Petinin verdiği hasar ve topladıkları."),
        [SkillType.Looting] = new("Ganimet Toplama", SkillGroup.Collecting, SkillKind.Main, SkillLine.Open, 1,
            "Yaratıkların bıraktığı kutulardan toplanan her birim."),
        [SkillType.Mining] = new("Madencilik", SkillGroup.Mining, SkillKind.Main, SkillLine.Mining, 1,
            "Maden araçlarıyla asteroitlerden kazılan her birim; değerli olanlar daha çok."),
        [SkillType.RockMining] = Support("Asteroit Kazısı", SkillGroup.Mining, SkillLine.Mining, "Maden asteroitlerinden kazılan birimler."),
        [SkillType.CrystalCutting] = Support("Kristal Kesimi", SkillGroup.Mining, SkillLine.Mining, "Kristal asteroitlerinden kesilen birimler."),
        [SkillType.ShipStarter] = Ship(ShipType.Starter, 0.5),
        [SkillType.ShipLancer] = Ship(ShipType.Lancer, 1),
        [SkillType.ShipBastion] = Ship(ShipType.Bastion, 2),
        [SkillType.ShipFalcon] = Ship(ShipType.Falcon, 3),
        [SkillType.ShipTitan] = Ship(ShipType.Titan, 5),
        [SkillType.ShipAdmiral] = Ship(ShipType.Admiral, 8),
        [SkillType.ShipMole] = Ship(ShipType.Mole, 1, SkillLine.Mining),
        [SkillType.ShipMule] = Ship(ShipType.Mule, 3, SkillLine.Mining),
        [SkillType.ShipMammoth] = Ship(ShipType.Mammoth, 6, SkillLine.Mining),
        [SkillType.DroneSpark] = Drone(DroneType.Spark, 1),
        [SkillType.DroneSentinel] = Drone(DroneType.Sentinel, 2),
        [SkillType.DroneGuardian] = Drone(DroneType.Guardian, 3),
    };

    private static SkillStats Support(string name, SkillGroup group, SkillLine line, string earned) =>
        new(name, group, SkillKind.Support, line, 0.5, earned);

    private static SkillStats Ship(ShipType ship, double difficulty, SkillLine line = SkillLine.Open) => new(ShipCatalog.Get(ship).Name, SkillGroup.Ships, SkillKind.Ship,
        line, difficulty, "Bu gemiyle uçarken kazanılan bütün yetenek deneyiminin yarısı.");

    private static SkillStats Drone(DroneType drone, double difficulty) => new(DroneCatalog.Get(drone).Name, SkillGroup.Drones, SkillKind.Drone,
        SkillLine.Drones, difficulty, "Bu modeldeki dronların silahlarının verdiği hasar.");

    public static readonly IReadOnlyList<SkillType> All = Skills.Keys.ToList();

    public static bool IsKnown(SkillType skill) => Skills.ContainsKey(skill);

    public static SkillStats Get(SkillType skill) =>
        Skills.TryGetValue(skill, out var stats) ? stats : throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.");

    public static IEnumerable<SkillType> In(SkillGroup group) => All.Where(skill => Get(skill).Group == group);

    /// <summary>XP in all for a level at difficulty 1 (0 for level 0).</summary>
    public static double Threshold(int level) => level <= 0 ? 0 : Thresholds[Math.Min(level, MaxLevel) - 1];

    /// <summary>XP in all that <paramref name="skill"/> needs for <paramref name="level"/> (0 for level 0).</summary>
    public static double XpFor(SkillType skill, int level) => Threshold(level) * Get(skill).Difficulty;

    /// <summary>The level <paramref name="xp"/> is enough for.</summary>
    public static int LevelAt(SkillType skill, double xp)
    {
        var level = 0;
        while (level < MaxLevel && xp >= XpFor(skill, level + 1)) level++;
        return level;
    }

    /// <summary>The skill of flying a player ship.</summary>
    public static SkillType Of(ShipType ship) => ship switch
    {
        ShipType.Starter => SkillType.ShipStarter,
        ShipType.Lancer => SkillType.ShipLancer,
        ShipType.Bastion => SkillType.ShipBastion,
        ShipType.Falcon => SkillType.ShipFalcon,
        ShipType.Titan => SkillType.ShipTitan,
        ShipType.Admiral => SkillType.ShipAdmiral,
        ShipType.Mole => SkillType.ShipMole,
        ShipType.Mule => SkillType.ShipMule,
        ShipType.Mammoth => SkillType.ShipMammoth,
        _ => throw new ArgumentOutOfRangeException(nameof(ship), ship, "Not a player ship."),
    };

    /// <summary>The skill of using a drone model.</summary>
    public static SkillType Of(DroneType drone) => drone switch
    {
        DroneType.Spark => SkillType.DroneSpark,
        DroneType.Sentinel => SkillType.DroneSentinel,
        DroneType.Guardian => SkillType.DroneGuardian,
        _ => throw new ArgumentOutOfRangeException(nameof(drone), drone, "Unknown drone type."),
    };

    /// <summary>The ship model a ship skill is about (null for the others).</summary>
    public static ShipType? ShipOf(SkillType skill) =>
        ShipCatalog.PlayerShips.Where(ship => Of(ship) == skill).Select(ship => (ShipType?)ship).FirstOrDefault();

    /// <summary>The drone model a drone skill is about (null for the others).</summary>
    public static DroneType? DroneOf(SkillType skill) =>
        DroneCatalog.All.Where(drone => Of(drone) == skill).Select(drone => (DroneType?)drone).FirstOrDefault();
}
