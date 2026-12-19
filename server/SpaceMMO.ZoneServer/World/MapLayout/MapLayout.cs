using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// NPC areas of each map (<see cref="MapCatalog"/>; what lives where is <see cref="MapContents"/>), by the map's tier: NPCs get stronger from f-1 to f-7, the
/// strongest map (Fenrir and Ymir); f-6 has Kybele and the lone Korybant; f-8, a base map, holds only Maya, milder
/// again; the shared 4-1 sits between f-4 and f-5.
/// Every map has a few bosses of its kinds (<see cref="ShipRank.Boss"/>); 4-2 holds all the ubers and nothing else,
/// 4-3 beyond it the strongest bosses. Packs are spread over areas around the middle of the map, clear of the
/// station and of the gates on the edges. f-1 keeps passive Ikarus close to the station for new players.
/// <para>
/// The pirate maps hold only the pirates (Korsar, Turgut, Barbaros; no bosses), stronger from 5-1 to 5-3; 5-3
/// also has the ore fields (<see cref="OreFieldsFor"/>), with pirates around them.
/// </para>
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

    /// <summary>Where ore grows on a map (<see cref="MapContents.OreRegions"/>: only on 5-3).</summary>
    public static IReadOnlyList<OreFieldConfig> OreFieldsFor(MapDefinition map) =>
        MapContents.OreRegions(map).Select(r => new OreFieldConfig(r.Center, r.Radius, r.Count, r.GrowMs, r.Crystals)).ToList();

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
        var special = map.Id is MapCatalog.Crossing or MapCatalog.UberMap or MapCatalog.DeepMap || map.Pirate;
        if (!special && map.Tier <= 1) return HomeSpawners;
        var key = special ? map.Id : map.Tier;
        if (Cache.TryGetValue(key, out var cached)) return cached;
        return Cache[key] = Spread(MapContents.Creatures(map));
    }

    /// <summary>Splits each kind into packs of up to <see cref="PackSize"/>, filling the areas in turn.</summary>
    private static IReadOnlyList<SpawnerConfig> Spread(IReadOnlyList<(ShipType Type, int Count)> kinds)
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
