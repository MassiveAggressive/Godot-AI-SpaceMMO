using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Raw materials: what they strengthen when put in (<see cref="HangarRules.UseMaterial"/>) and what NPCs leave
/// behind. Each strengthens by <see cref="BoostFactor"/>: Lumen the laser ammunition (one unit for
/// <see cref="LaserRoundsPerUnit"/> rounds), Pyrox the rockets (one unit per rocket), Aegit the shield and Velox the
/// speed generators (one unit for <see cref="GeneratorBoostMs"/> of play). Stations buy them all.
/// </summary>
public static class MaterialCatalog
{
    public const float BoostFactor = 1.1f;
    public const int LaserRoundsPerUnit = 10;
    public const int GeneratorBoostMs = 10 * 60 * 1000;

    private static readonly Dictionary<MaterialType, MaterialStats> Materials = new()
    {
        [MaterialType.Lumen] = new("Lümen", 8, MaterialUse.LaserAmmo),
        [MaterialType.Pyrox] = new("Piroks", 12, MaterialUse.Rocket),
        [MaterialType.Aegit] = new("Egit", 30, MaterialUse.Shield),
        [MaterialType.Velox] = new("Veloks", 30, MaterialUse.Speed),
    };

    /// <summary>All materials, in display order.</summary>
    public static readonly IReadOnlyList<MaterialType> All = Materials.Keys.ToList();

    public static bool IsKnown(MaterialType type) => Materials.ContainsKey(type);

    public static MaterialStats Get(MaterialType type) =>
        Materials.TryGetValue(type, out var stats)
            ? stats
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown material.");

    /// <summary>Whether the material strengthens a generator for a time (rather than ammunition per use).</summary>
    public static bool IsTimed(MaterialType type) => Get(type).Use is MaterialUse.Shield or MaterialUse.Speed;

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

    /// <summary>
    /// What an NPC of this kind leaves behind: <see cref="DropAmount"/> units shared out at random, laser and rocket
    /// materials more often than the generator ones.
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
        return drop;
    }
}
