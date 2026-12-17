namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Every ammunition type: laser ammunition, rockets of the rocket launcher, rockets of the multi rocket launcher and
/// mines. Client and server read the same table.
/// </summary>
public static class AmmoCatalog
{
    private static readonly Dictionary<AmmoType, AmmoStats> Types = new()
    {
        [AmmoType.Standard] = new("Standart", "1", 1f, 1),
        [AmmoType.Dense] = new("Yoğun", "2", 2f, 2),
        [AmmoType.Plasma] = new("Plazma", "3", 3f, 5),
        [AmmoType.Rocket1] = new("R-1 Roket", "R1", 1f, 10, AmmoKind.Rocket, Damage: 250),
        [AmmoType.Rocket2] = new("R-2 Roket", "R2", 1f, 25, AmmoKind.Rocket, Damage: 450),
        [AmmoType.Rocket3] = new("R-3 Roket", "R3", 1f, 50, AmmoKind.Rocket, Damage: 700),
        [AmmoType.Salvo1] = new("Ç-1 Salvo Roketi", "Ç1", 1f, 8, AmmoKind.Salvo, Damage: 200),
        [AmmoType.Salvo2] = new("Ç-2 Salvo Roketi", "Ç2", 1f, 20, AmmoKind.Salvo, Damage: 380),
        [AmmoType.Salvo3] = new("Ç-3 Salvo Roketi", "Ç3", 1f, 40, AmmoKind.Salvo, Damage: 600),
        [AmmoType.BlastMine] = new("Patlayıcı Mayın", "PM", 1f, 150, AmmoKind.Mine, Damage: 2500, Radius: 20f),
        [AmmoType.SlowMine] = new("Yavaşlatıcı Mayın", "YM", 1f, 100, AmmoKind.Mine, Radius: 30f, SlowPercent: 50,
            EffectMs: 6000),
    };

    /// <summary>All types: laser ammunition, rockets, salvo rockets, mines.</summary>
    public static readonly IReadOnlyList<AmmoType> All = Types.Keys.ToList();

    /// <summary>Laser ammunition, in the order of their keys.</summary>
    public static readonly IReadOnlyList<AmmoType> Lasers = Of(AmmoKind.Laser);

    /// <summary>Rockets of the rocket launcher, weakest first.</summary>
    public static readonly IReadOnlyList<AmmoType> Rockets = Of(AmmoKind.Rocket);

    /// <summary>Rockets of the multi rocket launcher, weakest first.</summary>
    public static readonly IReadOnlyList<AmmoType> Salvos = Of(AmmoKind.Salvo);

    public static readonly IReadOnlyList<AmmoType> Mines = Of(AmmoKind.Mine);

    public static bool IsKnown(AmmoType type) => Types.ContainsKey(type);

    /// <summary>Rockets of the rocket launcher.</summary>
    public static bool IsRocket(AmmoType type) => KindOf(type) == AmmoKind.Rocket;

    /// <summary>Rockets of the multi rocket launcher.</summary>
    public static bool IsSalvo(AmmoType type) => KindOf(type) == AmmoKind.Salvo;

    public static bool IsMine(AmmoType type) => KindOf(type) == AmmoKind.Mine;

    public static bool IsLaser(AmmoType type) => KindOf(type) == AmmoKind.Laser;

    /// <summary>The kind of a known type (0 for an unknown one).</summary>
    public static AmmoKind KindOf(AmmoType type) => Types.TryGetValue(type, out var stats) ? stats.Kind : 0;

    public static AmmoStats Get(AmmoType type) =>
        Types.TryGetValue(type, out var stats)
            ? stats
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown ammo type.");

    private static List<AmmoType> Of(AmmoKind kind) => Types.Where(pair => pair.Value.Kind == kind).Select(pair => pair.Key).ToList();
}
