using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Raw materials, all named after real elements and substances: what they strengthen when put in
/// (<see cref="HangarRules.UseMaterial"/>), what NPCs leave behind and what they are worth. Each boosting material
/// strengthens by <see cref="BoostFactor"/>: neon the laser ammunition (one unit for <see cref="LaserRoundsPerUnit"/>
/// rounds), hydrazine the rockets (one unit per rocket), titanium the shield and xenon the speed (one unit
/// for <see cref="TimedBoostMs"/> of real time). Stations buy them for credits.
/// <para>
/// The pirate materials are found only on the pirate maps: quartz, amethyst and iridium crystals in 5-5's ore fields
/// (<see cref="RollCrystal"/>), helium-3 and tritium left by pirates on top of the usual drop. They strengthen nothing
/// and only the outpost on 5-4 takes them, for energy (<see cref="MaterialStats.Energy"/>).
/// </para>
/// <para>
/// Ore (iron, copper and nickel on the factions' maps; gold, platinum and, in rich fields, rhodium on the shared ones)
/// strengthens nothing either: every station buys it.
/// </para>
/// </summary>
public static class MaterialCatalog
{
    public const float BoostFactor = 1.1f;
    public const int LaserRoundsPerUnit = 10;
    public const int TimedBoostMs = 10 * 60 * 1000;
    /// <summary>How long (ms) a ship or pet must stay on a creature's loot box to take it.</summary>
    public const int LootGatherMs = 300;

    /// <summary>How many units a crystal of this kind holds (at random in between, big ones rarer: <see cref="RollOreAmount"/>).</summary>
    public static (int Min, int Max) OreAmountRange(MaterialType crystal) => crystal switch
    {
        MaterialType.Quartz => (40, 150),
        MaterialType.Amethyst => (30, 110),
        MaterialType.Iridium => (20, 60),
        MaterialType.Iron or MaterialType.Copper => (40, 150),
        MaterialType.Nickel => (35, 120),
        MaterialType.Gold => (25, 90),
        MaterialType.Platinum => (20, 75),
        MaterialType.Rhodium => (15, 50),
        _ => (1, 1),
    };

    /// <summary>
    /// How many units an asteroid of this material holds. Asteroids lie in the same fields as the small pieces; both are
    /// mined with tools (<see cref="MiningMath"/>).
    /// </summary>
    public static (int Min, int Max) RockAmountRange(MaterialType material) => material switch
    {
        MaterialType.Iron or MaterialType.Copper => (800, 2500),
        MaterialType.Nickel => (700, 2000),
        MaterialType.Gold => (500, 1600),
        MaterialType.Platinum => (400, 1200),
        MaterialType.Rhodium => (250, 750),
        MaterialType.Quartz => (600, 1800),
        MaterialType.Amethyst => (450, 1300),
        MaterialType.Iridium => (250, 700),
        _ => (1, 1),
    };

    public static int RollRockAmount(MaterialType material, Random random)
    {
        var (min, max) = RockAmountRange(material);
        return random.Next(min, max + 1);
    }

    /// <summary>The units of a crystal that grows: in its range, a bigger amount less often (weight 1 / n^1.5).</summary>
    public static int RollOreAmount(MaterialType crystal, Random random)
    {
        var (min, max) = OreAmountRange(crystal);
        var weights = Enumerable.Range(min, max - min + 1).Select(n => 1.0 / Math.Pow(n, 1.5)).ToList();
        var roll = random.NextDouble() * weights.Sum();
        for (var i = 0; i < weights.Count; i++)
        {
            if (roll < weights[i]) return min + i;
            roll -= weights[i];
        }
        return min;
    }

    private static readonly Dictionary<MaterialType, MaterialStats> Materials = new()
    {
        [MaterialType.Lumen] = new("Neon", 8, MaterialUse.LaserAmmo),
        [MaterialType.Pyrox] = new("Hidrazin", 12, MaterialUse.Rocket),
        [MaterialType.Aegit] = new("Titanyum", 30, MaterialUse.Shield),
        [MaterialType.Velox] = new("Ksenon", 30, MaterialUse.Speed),
        [MaterialType.Quartz] = new("Kuvars", 0, MaterialUse.None, Energy: 1),
        [MaterialType.Amethyst] = new("Ametist", 0, MaterialUse.None, Energy: 3),
        [MaterialType.Iridium] = new("İridyum", 0, MaterialUse.None, Energy: 10),
        [MaterialType.Helium3] = new("Helyum-3", 0, MaterialUse.None, Energy: 4),
        [MaterialType.Tritium] = new("Trityum", 0, MaterialUse.None, Energy: 8),
        [MaterialType.Iron] = new("Demir", 4, MaterialUse.None),
        [MaterialType.Copper] = new("Bakır", 7, MaterialUse.None),
        [MaterialType.Nickel] = new("Nikel", 12, MaterialUse.None),
        [MaterialType.Gold] = new("Altın", 70, MaterialUse.None),
        [MaterialType.Platinum] = new("Platin", 120, MaterialUse.None),
        [MaterialType.Rhodium] = new("Rodyum", 400, MaterialUse.None),
    };

    /// <summary>How often each crystal grows in an ore field (weights).</summary>
    private static readonly (MaterialType Type, int Weight)[] Crystals =
        [(MaterialType.Quartz, 60), (MaterialType.Amethyst, 30), (MaterialType.Iridium, 10)];

    /// <summary>All materials, in display order.</summary>
    public static readonly IReadOnlyList<MaterialType> All = Materials.Keys.ToList();

    /// <summary>The materials that strengthen something, in the order of what they strengthen.</summary>
    public static readonly IReadOnlyList<MaterialType> Boosting = All.Where(type => Get(type).Use != MaterialUse.None).ToList();

    /// <summary>The crystals of 5-5's ore fields.</summary>
    public static readonly IReadOnlyList<MaterialType> CrystalTypes = Crystals.Select(c => c.Type).ToList();

    public static bool IsKnown(MaterialType type) => Materials.ContainsKey(type);

    public static MaterialStats Get(MaterialType type) =>
        Materials.TryGetValue(type, out var stats)
            ? stats
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown material.");

    /// <summary>Whether the material strengthens the shield or the speed for a time (rather than ammunition per use).</summary>
    public static bool IsTimed(MaterialType type) => Get(type).Use is MaterialUse.Shield or MaterialUse.Speed;

    /// <summary>The materials that strengthen <paramref name="use"/>.</summary>
    public static IEnumerable<MaterialType> For(MaterialUse use) => Boosting.Where(type => Get(type).Use == use);

    /// <summary>
    /// How many units in all an NPC of this kind leaves behind: more for stronger ones; a boss 4 times, an uber
    /// 8 times as much as its kind.
    /// </summary>
    public static int DropAmount(ShipType type) => ShipCatalog.RankOf(type) switch
    {
        ShipRank.Boss => ShipCatalog.BossFactor * KindDropAmount(ShipCatalog.KindOf(type)),
        ShipRank.Uber => 2 * ShipCatalog.BossFactor * KindDropAmount(ShipCatalog.KindOf(type)),
        _ => KindDropAmount(type),
    };

    private static int KindDropAmount(ShipType type) => type switch
    {
        ShipType.Ikarus => 2,
        ShipType.Hermes => 3,
        ShipType.Spartakus => 4,
        ShipType.Atalanta => 6,
        ShipType.Maya => 6,
        ShipType.Attila => 8,
        ShipType.Fenrir => 10,
        ShipType.Kybele => 10,
        ShipType.Atlas => 16,
        ShipType.Athena => 24,
        ShipType.Leonidas => 30,
        ShipType.Ymir => 45,
        ShipType.Korybant => 120,
        ShipType.Korsar => 14,
        ShipType.Turgut => 28,
        ShipType.Barbaros => 60,
        _ => 0,
    };

    /// <summary>The pirate materials (helium-3, tritium) a pirate leaves on top of its usual drop.</summary>
    public static int PirateDropAmount(ShipType type) => type switch
    {
        ShipType.Korsar => 3,
        ShipType.Turgut => 6,
        ShipType.Barbaros => 14,
        _ => 0,
    };

    /// <summary>
    /// What an NPC of this kind leaves behind: <see cref="DropAmount"/> units shared out at random, laser and rocket
    /// materials more often than the shield and speed ones; a pirate adds <see cref="PirateDropAmount"/> units of helium-3
    /// and tritium.
    /// </summary>
    public static Dictionary<MaterialType, int> RollDrop(ShipType type, Random random)
    {
        var drop = new Dictionary<MaterialType, int>();
        for (var i = DropAmount(type); i > 0; i--)
        {
            var roll = random.Next(100);
            var material = roll < 35 ? MaterialType.Lumen
                : roll < 60 ? MaterialType.Pyrox
                : roll < 80 ? MaterialType.Aegit
                : MaterialType.Velox;
            drop[material] = drop.GetValueOrDefault(material) + 1;
        }
        for (var i = PirateDropAmount(type); i > 0; i--)
        {
            var material = random.Next(100) < 70 ? MaterialType.Helium3 : MaterialType.Tritium;
            drop[material] = drop.GetValueOrDefault(material) + 1;
        }
        return drop;
    }

    /// <summary>The crystal that grows next in an ore field, by the weights: common ones more often.</summary>
    public static MaterialType RollCrystal(Random random) => RollCrystal(random, Crystals);

    /// <summary>The crystal that grows next in a region that grows <paramref name="crystals"/>, by their weights.</summary>
    public static MaterialType RollCrystal(Random random, IReadOnlyList<(MaterialType Type, int Weight)> crystals)
    {
        var roll = random.Next(crystals.Sum(c => c.Weight));
        foreach (var (type, weight) in crystals)
        {
            if (roll < weight) return type;
            roll -= weight;
        }
        return crystals[0].Type;
    }
}
