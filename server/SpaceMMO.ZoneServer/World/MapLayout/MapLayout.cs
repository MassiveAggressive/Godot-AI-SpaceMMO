using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// NPC areas of each map (<see cref="MapCatalog"/>), by the map's tier: NPCs get stronger from f-1 to f-7, the
/// strongest map (with a few Colossi); f-8, a base map, is milder again; the shared 4-1 sits between f-4 and f-5.
/// Every map has a few bosses of its kinds (<see cref="ShipRank.Boss"/>); 4-2 holds all the ubers and nothing else,
/// 4-3 beyond it the strongest bosses. Packs are spread over areas around the middle of the map, clear of the
/// station and of the gates on the edges. f-1 keeps passive Drifters close to the station for new players.
/// </summary>
public static class MapLayout
{
    private const float PackRadius = 170f;
    private const int PackSize = 6;

    /// <summary>Areas for packs, clear of the station's safe zone and of the gates.</summary>
    private static readonly Vector2[] Areas =
    [
        new(550, 330), new(1450, 870), new(1450, 330), new(550, 870), new(1000, 280), new(1000, 920),
    ];

    /// <summary>What each tier holds: kinds and how many of each.</summary>
    private static readonly Dictionary<int, (ShipType Type, int Count)[]> ByTier = new()
    {
        [2] = [(ShipType.Drifter, 6), (ShipType.Skitter, 12), (ShipType.Marauder, 3), (ShipType.BossSkitter, 1), (ShipType.BossMarauder, 1)],
        [3] = [(ShipType.Skitter, 6), (ShipType.Marauder, 12), (ShipType.Hornet, 3), (ShipType.BossMarauder, 1), (ShipType.BossHornet, 1)],
        [4] = [(ShipType.Marauder, 8), (ShipType.Hornet, 12), (ShipType.Brute, 2), (ShipType.BossHornet, 2)],
        [5] = [(ShipType.Brute, 14), (ShipType.Warden, 6), (ShipType.BossBrute, 2), (ShipType.BossWarden, 1)],
        [6] = [(ShipType.Brute, 6), (ShipType.Warden, 14), (ShipType.Ravager, 3), (ShipType.BossWarden, 2), (ShipType.BossRavager, 1)],
        [7] = [(ShipType.Warden, 6), (ShipType.Ravager, 14), (ShipType.Colossus, 2), (ShipType.BossRavager, 2), (ShipType.BossColossus, 1)],
        [8] = [(ShipType.Hornet, 8), (ShipType.Brute, 10), (ShipType.Warden, 4), (ShipType.BossBrute, 1), (ShipType.BossWarden, 1)],
    };

    /// <summary>The shared 4-1: between f-4 and f-5.</summary>
    private static readonly (ShipType Type, int Count)[] Crossing =
        [(ShipType.Hornet, 10), (ShipType.Brute, 10), (ShipType.Warden, 3), (ShipType.BossHornet, 1), (ShipType.BossBrute, 1)];

    /// <summary>4-2: every uber, and only there.</summary>
    private static readonly (ShipType Type, int Count)[] Ubers =
    [
        (ShipType.UberDrifter, 4), (ShipType.UberSkitter, 4), (ShipType.UberMarauder, 4), (ShipType.UberHornet, 3),
        (ShipType.UberBrute, 3), (ShipType.UberWarden, 2), (ShipType.UberRavager, 2), (ShipType.UberColossus, 1),
    ];

    /// <summary>4-3: the strongest bosses.</summary>
    private static readonly (ShipType Type, int Count)[] Deep =
        [(ShipType.BossBrute, 6), (ShipType.BossWarden, 6), (ShipType.BossRavager, 4), (ShipType.BossColossus, 2)];

    /// <summary>f-1: passive Drifters around the station for new players, a few Skitters further out, one boss.</summary>
    public static readonly IReadOnlyList<SpawnerConfig> HomeSpawners =
    [
        new(ShipType.Drifter, new Vector2(1250, 600), Radius: 160, Count: 10, RespawnDelayMs: 8000),
        new(ShipType.Drifter, new Vector2(780, 470), Radius: 180, Count: 6, RespawnDelayMs: 8000),
        new(ShipType.Skitter, new Vector2(1450, 330), Radius: 180, Count: 2, RespawnDelayMs: 10_000),
        new(ShipType.Skitter, new Vector2(550, 870), Radius: 180, Count: 2, RespawnDelayMs: 10_000),
        new(ShipType.BossDrifter, new Vector2(1450, 870), Radius: 120, Count: 1, RespawnDelayMs: RespawnDelay(ShipType.BossDrifter)),
    ];

    private static readonly Dictionary<int, IReadOnlyList<SpawnerConfig>> Cache = new();

    public static IReadOnlyList<SpawnerConfig> For(MapDefinition map)
    {
        if (map.Id != MapCatalog.Crossing && map.Id != MapCatalog.UberMap && map.Id != MapCatalog.DeepMap && map.Tier <= 1)
            return HomeSpawners;
        var key = map.Id is MapCatalog.Crossing or MapCatalog.UberMap or MapCatalog.DeepMap ? map.Id : map.Tier;
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var kinds = map.Id switch
        {
            MapCatalog.Crossing => Crossing,
            MapCatalog.UberMap => Ubers,
            MapCatalog.DeepMap => Deep,
            _ => ByTier[Math.Min(map.Tier, 8)],
        };
        return Cache[key] = Spread(kinds);
    }

    /// <summary>Splits each kind into packs of up to <see cref="PackSize"/>, filling the areas in turn.</summary>
    private static IReadOnlyList<SpawnerConfig> Spread((ShipType Type, int Count)[] kinds)
    {
        var spawners = new List<SpawnerConfig>();
        var area = 0;
        foreach (var (type, count) in kinds)
        {
            var packs = (count + PackSize - 1) / PackSize;
            for (var i = 0; i < packs; i++)
            {
                var size = count / packs + (i < count % packs ? 1 : 0);
                spawners.Add(new SpawnerConfig(type, Areas[area++ % Areas.Length], PackRadius, size, RespawnDelay(type)));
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
            ShipType.Drifter or ShipType.Skitter => 8000,
            ShipType.Marauder or ShipType.Hornet => 12_000,
            ShipType.Colossus => 90_000,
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
