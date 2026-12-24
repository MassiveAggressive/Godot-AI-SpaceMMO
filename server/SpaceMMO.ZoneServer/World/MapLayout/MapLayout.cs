using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// NPC areas of each map (<see cref="MapCatalog"/>; what lives where is <see cref="MapContents"/>): packs are spread over
/// areas around the middle of the map (<see cref="Areas"/>, more of them on the wide shared maps), clear of the station and of
/// the gates on the edges. f-1 keeps passive Ikarus close to the station for new players. Also where ore grows
/// (<see cref="OreFieldsFor"/>), with NPCs around it.
/// </summary>
public static class MapLayout
{
    private const float PackRadius = 170f;
    private const int PackSize = 6;

    /// <summary>Areas for packs (shares of the map's size), clear of the station's safe zone and of the gates.</summary>
    private static readonly Vector2[] Areas =
    [
        new(0.275f, 0.275f), new(0.725f, 0.725f), new(0.725f, 0.275f), new(0.275f, 0.725f), new(0.5f, 0.235f), new(0.5f, 0.765f),
    ];

    /// <summary>The same for the wide shared maps.</summary>
    private static readonly Vector2[] WideAreas =
    [
        new(0.22f, 0.28f), new(0.78f, 0.72f), new(0.78f, 0.28f), new(0.22f, 0.72f), new(0.5f, 0.3f), new(0.5f, 0.7f),
        new(0.36f, 0.42f), new(0.64f, 0.58f), new(0.64f, 0.42f), new(0.36f, 0.58f), new(0.36f, 0.2f), new(0.64f, 0.8f),
    ];

    /// <summary>Where ore grows on a map (<see cref="MapContents.OreRegions"/>): per region its small pieces and its asteroids.</summary>
    public static IReadOnlyList<OreFieldConfig> OreFieldsFor(MapDefinition map) =>
        MapContents.OreRegions(map).SelectMany(r => new[]
        {
            new OreFieldConfig(r.Center, r.Radius, r.Count, r.GrowMs, r.Crystals),
            new OreFieldConfig(r.Center, r.Radius, r.Rocks, OreRegion.RockGrowMs, r.Crystals, Rocks: true),
        }).Where(field => field.Count > 0).ToList();

    /// <summary>f-1: passive Ikarus around the station for new players, a few Hermes further out, one boss.</summary>
    public static readonly IReadOnlyList<SpawnerConfig> HomeSpawners =
    [
        new(ShipType.Ikarus, new Vector2(1250, 600), Radius: 160, Count: 10, RespawnDelayMs: 8000),
        new(ShipType.Ikarus, new Vector2(780, 470), Radius: 180, Count: 6, RespawnDelayMs: 8000),
        new(ShipType.Hermes, new Vector2(1450, 330), Radius: 180, Count: 2, RespawnDelayMs: 8000),
        new(ShipType.Hermes, new Vector2(550, 870), Radius: 180, Count: 2, RespawnDelayMs: 8000),
        new(ShipType.BossIkarus, new Vector2(1450, 870), Radius: 120, Count: 1, RespawnDelayMs: RespawnDelay(ShipType.BossIkarus)),
    ];

    private static readonly Dictionary<int, IReadOnlyList<SpawnerConfig>> Cache = new();

    public static IReadOnlyList<SpawnerConfig> For(MapDefinition map)
    {
        if (map is { Tier: <= 1, IsMoon: false }) return HomeSpawners;
        if (Cache.TryGetValue(map.Id, out var cached)) return cached;
        var areas = (map.Width > WorldConfig.DefaultMapWidth ? WideAreas : Areas).Select(map.At).ToList();
        return Cache[map.Id] = Spread(MapContents.Creatures(map), areas);
    }

    /// <summary>Splits each kind into packs of up to <see cref="PackSize"/>, filling the areas in turn.</summary>
    private static IReadOnlyList<SpawnerConfig> Spread(IReadOnlyList<(ShipType Type, int Count)> kinds, IReadOnlyList<Vector2> areas)
    {
        var spawners = new List<SpawnerConfig>();
        var area = 0;
        foreach (var (type, count) in kinds)
        {
            var packs = (count + PackSize - 1) / PackSize;
            for (var i = 0; i < packs; i++)
            {
                var size = count / packs + (i < count % packs ? 1 : 0);
                spawners.Add(new SpawnerConfig(type, areas[area++ % areas.Count], PackRadius, size, RespawnDelay(type)));
            }
        }
        return spawners;
    }

    /// <summary>How long a killed NPC takes to come back: longer for stronger ones, bosses and ubers.</summary>
    private static int RespawnDelay(ShipType type)
    {
        var kind = ShipCatalog.KindOf(type);
        var delay = kind switch
        {
            ShipType.Ikarus or ShipType.Hermes => 8000,
            ShipType.Spartakus or ShipType.Atalanta or ShipType.Maya => 12_000,
            ShipType.Atlas or ShipType.Athena or ShipType.Leonidas or ShipType.Ymir => 60_000,
            ShipType.Korybant => 180_000,
            ShipType.Turgut => 40_000,
            ShipType.Barbaros => 90_000,
            _ => 20_000,
        };
        return ShipCatalog.RankOf(type) switch
        {
            ShipRank.Boss => Math.Max(delay * 3, 60_000),
            ShipRank.Uber => Math.Max(delay * 4, 120_000),
            _ => delay,
        };
    }
}
