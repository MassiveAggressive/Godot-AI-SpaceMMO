using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// What can be found on each map (<see cref="MapCatalog"/>), for the server to place it and the client to show where
/// (the map window's filters): the NPC kinds by the map's tier (stronger from f-1 to f-7; f-8 only Maya; 4-1 between
/// f-4 and f-5; 4-2 every uber; 4-3 the strongest bosses; the pirate maps only pirates), the ore regions where crystals
/// grow (only on 5-3, each with its own crystals) and the materials the NPCs leave behind.
/// </summary>
public static class MapContents
{
    /// <summary>f-1: passive Ikarus around the station for new players, a few Hermes, one boss.</summary>
    private static readonly (ShipType Type, int Count)[] Home =
        [(ShipType.Ikarus, 16), (ShipType.Hermes, 4), (ShipType.BossIkarus, 1)];

    /// <summary>What each tier holds: kinds and how many of each.</summary>
    private static readonly Dictionary<int, (ShipType Type, int Count)[]> ByTier = new()
    {
        [2] = [(ShipType.Ikarus, 8), (ShipType.Hermes, 12), (ShipType.BossIkarus, 1), (ShipType.BossHermes, 1)],
        [3] = [(ShipType.Hermes, 6), (ShipType.Spartakus, 10), (ShipType.Atalanta, 4), (ShipType.Atlas, 1), (ShipType.BossSpartakus, 1), (ShipType.BossAtalanta, 1)],
        [4] = [(ShipType.Spartakus, 8), (ShipType.Atalanta, 10), (ShipType.Athena, 1), (ShipType.BossSpartakus, 1), (ShipType.BossAtalanta, 1)],
        [5] = [(ShipType.Ikarus, 4), (ShipType.Hermes, 4), (ShipType.Attila, 12), (ShipType.Leonidas, 2), (ShipType.BossAttila, 1), (ShipType.BossLeonidas, 1)],
        [6] = [(ShipType.Fenrir, 10), (ShipType.Kybele, 8), (ShipType.Ymir, 2), (ShipType.Korybant, 1), (ShipType.BossFenrir, 1), (ShipType.BossKybele, 1)],
        [7] = [(ShipType.Fenrir, 14), (ShipType.Ymir, 4), (ShipType.BossFenrir, 2), (ShipType.BossYmir, 1)],
        [8] = [(ShipType.Maya, 20), (ShipType.BossMaya, 2)],
    };

    /// <summary>The shared 4-1: between f-4 and f-5.</summary>
    private static readonly (ShipType Type, int Count)[] Crossing =
        [(ShipType.Spartakus, 8), (ShipType.Atalanta, 8), (ShipType.Attila, 6), (ShipType.BossAtalanta, 1), (ShipType.BossAttila, 1)];

    /// <summary>4-2: every uber, and only there.</summary>
    private static readonly (ShipType Type, int Count)[] Ubers =
    [
        (ShipType.UberIkarus, 4), (ShipType.UberHermes, 4), (ShipType.UberSpartakus, 3), (ShipType.UberAtalanta, 3),
        (ShipType.UberMaya, 3), (ShipType.UberAttila, 2), (ShipType.UberFenrir, 2), (ShipType.UberKybele, 2),
        (ShipType.UberAtlas, 1), (ShipType.UberAthena, 1), (ShipType.UberLeonidas, 1), (ShipType.UberYmir, 1),
        (ShipType.UberKorybant, 1),
    ];

    /// <summary>4-3: the strongest bosses.</summary>
    private static readonly (ShipType Type, int Count)[] Deep =
    [
        (ShipType.BossFenrir, 4), (ShipType.BossKybele, 4), (ShipType.BossAthena, 3), (ShipType.BossLeonidas, 3),
        (ShipType.BossYmir, 3),
    ];

    /// <summary>The pirate maps, 5-1 .. 5-3.</summary>
    private static readonly Dictionary<int, (ShipType Type, int Count)[]> Pirates = new()
    {
        [MapCatalog.PirateGate] = [(ShipType.Korsar, 14), (ShipType.Turgut, 4)],
        [MapCatalog.PirateOutpost] = [(ShipType.Korsar, 10), (ShipType.Turgut, 8), (ShipType.Barbaros, 2)],
        [MapCatalog.PirateFields] = [(ShipType.Korsar, 12), (ShipType.Turgut, 8), (ShipType.Barbaros, 4)],
    };

    /// <summary>5-3's ore regions, off the line between its two gates, each growing its own crystals.</summary>
    private static readonly OreRegion[] PirateOreRegions =
    [
        new(new Vector2(650, 330), Radius: 110, Count: 14, GrowMs: 6000,
            [(MaterialType.Quartz, 80), (MaterialType.Amethyst, 20)]),
        new(new Vector2(1350, 330), Radius: 110, Count: 14, GrowMs: 6000,
            [(MaterialType.Amethyst, 70), (MaterialType.Iridium, 30)]),
        new(new Vector2(1000, 900), Radius: 140, Count: 20, GrowMs: 4000,
            [(MaterialType.Quartz, 50), (MaterialType.Amethyst, 30), (MaterialType.Iridium, 20)]),
    ];

    /// <summary>The NPC kinds on a map and how many of each.</summary>
    public static IReadOnlyList<(ShipType Type, int Count)> Creatures(MapDefinition map) => map.Id switch
    {
        MapCatalog.Crossing => Crossing,
        MapCatalog.UberMap => Ubers,
        MapCatalog.DeepMap => Deep,
        _ when map.Pirate => Pirates.GetValueOrDefault(map.Id, []),
        _ when map.Tier <= 1 => Home,
        _ => ByTier[Math.Min(map.Tier, 8)],
    };

    /// <summary>Where crystals grow on a map (only on 5-3).</summary>
    public static IReadOnlyList<OreRegion> OreRegions(MapDefinition map) =>
        map.Id == MapCatalog.PirateFields ? PirateOreRegions : [];

    /// <summary>The materials the NPCs of a map leave behind (anywhere they are): the boosting ones, and the pirates' own.</summary>
    public static IReadOnlyList<MaterialType> CreatureMaterials(MapDefinition map)
    {
        var kinds = Creatures(map).Select(c => c.Type).ToList();
        var materials = new List<MaterialType>();
        if (kinds.Any(kind => MaterialCatalog.DropAmount(kind) > 0)) materials.AddRange(MaterialCatalog.Boosting);
        if (kinds.Any(kind => MaterialCatalog.PirateDropAmount(kind) > 0)) materials.AddRange([MaterialType.Helium3, MaterialType.Tritium]);
        return materials;
    }
}
