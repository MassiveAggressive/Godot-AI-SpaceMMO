using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// What can be found on each map (<see cref="MapCatalog"/>), for the server to place it: the NPC kinds by the map's
/// tier (stronger from f-1 to f-9; f-10, a base map, only Maya; the shared maps in between; 4-5 every uber; 4-6 the
/// strongest bosses; the pirate maps only pirates), the ore regions (ordinary ore on the factions' maps, far more
/// valuable ore on the shared ones, most on the mining maps 4-2 and 4-3; the pirates' crystals on 5-5) and the rich
/// fields that turn up at random on the shared maps. A hunting moon holds its planet's NPCs in half the space (or less)
/// and no ore, a mining moon twice a faction map's ore (crystals on the pirates' moons) and a third of the NPCs.
/// </summary>
public static class MapContents
{
    /// <summary>f-1: passive Ikarus around the station for new players, a few Hermes, one boss.</summary>
    private static readonly (ShipType Type, int Count)[] Home =
        [(ShipType.Ikarus, 16), (ShipType.Hermes, 4), (ShipType.BossIkarus, 1)];

    /// <summary>What each of a faction's maps holds, by its tier: kinds and how many of each.</summary>
    private static readonly Dictionary<int, (ShipType Type, int Count)[]> ByTier = new()
    {
        [2] = [(ShipType.Ikarus, 8), (ShipType.Hermes, 12), (ShipType.BossIkarus, 1), (ShipType.BossHermes, 1)],
        [3] = [(ShipType.Hermes, 10), (ShipType.Spartakus, 8), (ShipType.Atlas, 1), (ShipType.BossHermes, 1), (ShipType.BossSpartakus, 1)],
        [4] = [(ShipType.Spartakus, 12), (ShipType.Atalanta, 4), (ShipType.Atlas, 1), (ShipType.BossSpartakus, 1), (ShipType.BossAtalanta, 1)],
        [5] = [(ShipType.Spartakus, 6), (ShipType.Atalanta, 12), (ShipType.Athena, 1), (ShipType.BossSpartakus, 1), (ShipType.BossAtalanta, 1)],
        [6] = [(ShipType.Ikarus, 4), (ShipType.Hermes, 4), (ShipType.Attila, 12), (ShipType.Leonidas, 1), (ShipType.BossAttila, 1)],
        [7] = [(ShipType.Attila, 8), (ShipType.Kybele, 6), (ShipType.Leonidas, 2), (ShipType.BossAttila, 1), (ShipType.BossLeonidas, 1)],
        [8] = [(ShipType.Kybele, 10), (ShipType.Fenrir, 8), (ShipType.Korybant, 1), (ShipType.BossKybele, 1), (ShipType.BossFenrir, 1)],
        [9] = [(ShipType.Fenrir, 14), (ShipType.Ymir, 4), (ShipType.BossFenrir, 2), (ShipType.BossYmir, 1)],
        [10] = [(ShipType.Maya, 20), (ShipType.BossMaya, 2)],
    };

    /// <summary>The shared and the pirate maps, each its own.</summary>
    private static readonly Dictionary<int, (ShipType Type, int Count)[]> ByMap = new()
    {
        // The crossing, beyond every f-6.
        [MapCatalog.Crossing] =
            [(ShipType.Spartakus, 12), (ShipType.Atalanta, 18), (ShipType.Attila, 12), (ShipType.BossAtalanta, 2), (ShipType.BossAttila, 1)],
        // The mining maps: guards around the ore.
        [MapCatalog.MiningMap] =
            [(ShipType.Atalanta, 12), (ShipType.Attila, 24), (ShipType.Leonidas, 2), (ShipType.BossAttila, 2)],
        [MapCatalog.RichMiningMap] =
            [(ShipType.Attila, 12), (ShipType.Kybele, 18), (ShipType.Fenrir, 12), (ShipType.Korybant, 1), (ShipType.BossKybele, 2)],
        [MapCatalog.OuterCrossing] =
            [(ShipType.Attila, 12), (ShipType.Fenrir, 24), (ShipType.Ymir, 4), (ShipType.BossFenrir, 2), (ShipType.BossLeonidas, 1)],
        // Every uber, and only there.
        [MapCatalog.UberMap] =
        [
            (ShipType.UberIkarus, 4), (ShipType.UberHermes, 4), (ShipType.UberSpartakus, 3), (ShipType.UberAtalanta, 3),
            (ShipType.UberMaya, 3), (ShipType.UberAttila, 2), (ShipType.UberFenrir, 2), (ShipType.UberKybele, 2),
            (ShipType.UberAtlas, 1), (ShipType.UberAthena, 1), (ShipType.UberLeonidas, 1), (ShipType.UberYmir, 1),
            (ShipType.UberKorybant, 1),
        ],
        // The strongest bosses.
        [MapCatalog.DeepMap] =
        [
            (ShipType.BossFenrir, 5), (ShipType.BossKybele, 5), (ShipType.BossAthena, 4), (ShipType.BossLeonidas, 4),
            (ShipType.BossYmir, 4),
        ],
        [MapCatalog.PirateGate] = [(ShipType.Korsar, 14), (ShipType.Turgut, 4)],
        [MapCatalog.PirateNorth] = [(ShipType.Korsar, 18), (ShipType.Turgut, 4), (ShipType.Barbaros, 1)],
        [MapCatalog.PirateSouth] = [(ShipType.Korsar, 6), (ShipType.Turgut, 12), (ShipType.Barbaros, 2)],
        [MapCatalog.PirateOutpost] = [(ShipType.Korsar, 10), (ShipType.Turgut, 8), (ShipType.Barbaros, 2)],
        [MapCatalog.PirateFields] = [(ShipType.Korsar, 12), (ShipType.Turgut, 8), (ShipType.Barbaros, 4)],
        [MapCatalog.PirateLair] = [(ShipType.Korsar, 8), (ShipType.Turgut, 12), (ShipType.Barbaros, 8)],
    };

    /// <summary>5-5's ore regions, off the line between its two gates, each growing its own crystals.</summary>
    private static readonly OreRegion[] PirateOreRegions =
    [
        new(new Vector2(650, 330), Radius: 110, Count: 14, GrowMs: 6000,
            [(MaterialType.Quartz, 80), (MaterialType.Amethyst, 20)], Rocks: 3),
        new(new Vector2(1350, 330), Radius: 110, Count: 14, GrowMs: 6000,
            [(MaterialType.Amethyst, 70), (MaterialType.Iridium, 30)], Rocks: 3),
        new(new Vector2(1000, 900), Radius: 140, Count: 20, GrowMs: 4000,
            [(MaterialType.Quartz, 50), (MaterialType.Amethyst, 30), (MaterialType.Iridium, 20)], Rocks: 4),
    ];

    // Where ore regions lie, as shares of the map's size: clear of the station in the middle and of the gates.
    private static readonly Vector2[] OreSpots = [new(0.32f, 0.5f), new(0.68f, 0.5f)];
    /// <summary>A mining moon has twice as many regions as a faction's map; its gate is in the west.</summary>
    private static readonly Vector2[] MoonOreSpots = [new(0.48f, 0.22f), new(0.48f, 0.78f), new(0.8f, 0.25f), new(0.8f, 0.75f)];
    /// <summary>A crystal moon stays far below 5-5, and has no iridium.</summary>
    private static readonly Vector2[] CrystalMoonSpots = [new(0.6f, 0.25f), new(0.6f, 0.75f)];
    private static readonly Vector2[] MiningOreSpots =
    [
        new(0.3f, 0.5f), new(0.7f, 0.5f), new(0.5f, 0.38f), new(0.5f, 0.62f), new(0.17f, 0.3f), new(0.83f, 0.7f),
        new(0.83f, 0.3f), new(0.17f, 0.7f),
    ];

    /// <summary>The NPC kinds on a map and how many of each.</summary>
    public static IReadOnlyList<(ShipType Type, int Count)> Creatures(MapDefinition map) =>
        map.Planet is { } planet ? MoonCreatures(map, MapCatalog.Get(planet))
        : ByMap.TryGetValue(map.Id, out var own) ? own
        : map.Tier <= 1 ? Home
        : ByTier[Math.Min(map.Tier, MapCatalog.FactionMaps)];

    /// <summary>
    /// A hunting moon has its planet's NPCs, bosses too (half of them for the wide shared maps, which hold far more); a
    /// mining moon a third of the ordinary ones. The lone Korybant stays on its planets.
    /// </summary>
    private static List<(ShipType Type, int Count)> MoonCreatures(MapDefinition moon, MapDefinition planet)
    {
        // 4-6 has nothing but bosses, too many for miners.
        if (moon.MoonJob == MoonJob.Mining && planet.Id == MapCatalog.DeepMap) return [(ShipType.Fenrir, 4), (ShipType.Ymir, 1)];
        var share = moon.MoonJob == MoonJob.Mining ? 3 : planet.Width > WorldConfig.DefaultMapWidth ? 2 : 1;
        return Creatures(planet)
            .Where(c => c.Type != ShipType.Korybant)
            .Where(c => moon.MoonJob == MoonJob.Hunting || ShipCatalog.RankOf(c.Type) == ShipRank.Normal)
            .Select(c => (c.Type, Count: c.Count / share))
            .Where(c => c.Count > 0).ToList();
    }

    /// <summary>Where ore grows on a map: ordinary ore on the factions' maps, gold and platinum on the shared ones.</summary>
    public static IReadOnlyList<OreRegion> OreRegions(MapDefinition map)
    {
        if (map.Id == MapCatalog.PirateFields) return PirateOreRegions;
        if (map.MoonJob == MoonJob.Hunting) return [];
        if (map.Pirate)
            return map.MoonJob != MoonJob.Mining ? []
                : CrystalMoonSpots.Select(at => new OreRegion(map.At(at), Radius: 90, Count: 7, GrowMs: 12_000,
                    [(MaterialType.Quartz, 70), (MaterialType.Amethyst, 30)], Rocks: 1)).ToList();
        if (map.Owner is not null)
        {
            (MaterialType, int)[] ordinary = map.Tier switch
            {
                <= 3 => [(MaterialType.Iron, 80), (MaterialType.Copper, 20)],
                <= 6 => [(MaterialType.Iron, 40), (MaterialType.Copper, 45), (MaterialType.Nickel, 15)],
                _ => [(MaterialType.Copper, 40), (MaterialType.Nickel, 60)],
            };
            return (map.IsMoon ? MoonOreSpots : OreSpots)
                .Select(at => new OreRegion(map.At(at), Radius: 80, Count: 8, GrowMs: 15_000, ordinary, Rocks: 4)).ToList();
        }
        var mining = map.Id is MapCatalog.MiningMap or MapCatalog.RichMiningMap;
        (MaterialType, int)[] precious = (map.Planet ?? map.Id) switch
        {
            MapCatalog.RichMiningMap => [(MaterialType.Gold, 55), (MaterialType.Platinum, 45)],
            MapCatalog.UberMap or MapCatalog.DeepMap => [(MaterialType.Gold, 65), (MaterialType.Platinum, 35)],
            _ => [(MaterialType.Nickel, 30), (MaterialType.Gold, 60), (MaterialType.Platinum, 10)],
        };
        if (map.IsMoon)
            return MoonOreSpots.Select(at => new OreRegion(map.At(at), Radius: 80, Count: 8, GrowMs: 20_000, precious, Rocks: 4)).ToList();
        return (mining ? MiningOreSpots : OreSpots)
            .Select(at => new OreRegion(map.At(at), Radius: 120, Count: mining ? 14 : 8, GrowMs: mining ? 10_000 : 20_000, precious, Rocks: mining ? 6 : 4))
            .ToList();
    }

    /// <summary>
    /// The rich fields that turn up at random places of a shared planet (null elsewhere): far more often on the mining maps.
    /// </summary>
    public static RichOre? RichOre(MapDefinition map)
    {
        if (map.Owner is not null || map.Pirate || map.IsMoon) return null;
        const int minute = 60_000;
        var mining = map.Id is MapCatalog.MiningMap or MapCatalog.RichMiningMap;
        return new RichOre(mining ? 4 * minute : 15 * minute, mining ? 8 * minute : 30 * minute, LifetimeMs: 10 * minute,
            Radius: 60, Count: 12, [(MaterialType.Rhodium, 60), (MaterialType.Platinum, 40)], Rocks: 5);
    }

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
