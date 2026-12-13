using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// NPC areas of each map (<see cref="MapCatalog"/>), by the map's tier: NPCs get stronger from f-1 to f-7, the
/// strongest map (with a few Colossi); f-8, a base map, is milder again; the shared 4-1 sits between f-4 and f-5.
/// Packs are spread over areas around the middle of the map, clear of the station and of the gates on the edges.
/// f-1 keeps passive Drifters close to the station for new players.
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
        [2] = [(ShipType.Drifter, 6), (ShipType.Skitter, 12), (ShipType.Marauder, 3)],
        [3] = [(ShipType.Skitter, 6), (ShipType.Marauder, 12), (ShipType.Hornet, 3)],
        [4] = [(ShipType.Marauder, 8), (ShipType.Hornet, 12), (ShipType.Brute, 2)],
        [5] = [(ShipType.Brute, 14), (ShipType.Warden, 6)],
        [6] = [(ShipType.Brute, 6), (ShipType.Warden, 14), (ShipType.Ravager, 3)],
        [7] = [(ShipType.Warden, 6), (ShipType.Ravager, 14), (ShipType.Colossus, 2)],
        [8] = [(ShipType.Hornet, 8), (ShipType.Brute, 10), (ShipType.Warden, 4)],
    };

    /// <summary>The shared 4-1: between f-4 and f-5.</summary>
    private static readonly (ShipType Type, int Count)[] Crossing =
        [(ShipType.Hornet, 10), (ShipType.Brute, 10), (ShipType.Warden, 3)];

    /// <summary>f-1: passive Drifters around the station for new players, a few Skitters further out.</summary>
    public static readonly IReadOnlyList<SpawnerConfig> HomeSpawners =
    [
        new(ShipType.Drifter, new Vector2(1250, 600), Radius: 160, Count: 10, RespawnDelayMs: 8000),
        new(ShipType.Drifter, new Vector2(780, 470), Radius: 180, Count: 6, RespawnDelayMs: 8000),
        new(ShipType.Skitter, new Vector2(1450, 330), Radius: 180, Count: 2, RespawnDelayMs: 10_000),
        new(ShipType.Skitter, new Vector2(550, 870), Radius: 180, Count: 2, RespawnDelayMs: 10_000),
    ];

    private static readonly Dictionary<int, IReadOnlyList<SpawnerConfig>> Cache = new();

    public static IReadOnlyList<SpawnerConfig> For(MapDefinition map)
    {
        if (map.Id == MapCatalog.Crossing) return Cache.TryGetValue(map.Id, out var c) ? c : Cache[map.Id] = Spread(Crossing);
        if (map.Tier <= 1) return HomeSpawners;
        if (Cache.TryGetValue(map.Tier, out var cached)) return cached;
        return Cache[map.Tier] = Spread(ByTier[Math.Min(map.Tier, 8)]);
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

    private static int RespawnDelay(ShipType type) => type switch
    {
        ShipType.Drifter or ShipType.Skitter => 8000,
        ShipType.Marauder or ShipType.Hornet => 12_000,
        ShipType.Colossus => 90_000,
        _ => 20_000,
    };
}
