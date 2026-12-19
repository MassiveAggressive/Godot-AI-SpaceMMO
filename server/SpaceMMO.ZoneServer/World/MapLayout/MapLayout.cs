using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// NPC areas of each map (<see cref="MapCatalog"/>), by the map's tier: NPCs get stronger from f-1 to f-7, the
/// strongest map (Fenrir and Ymir); f-6 has Kybele and the lone Korybant; f-8, a base map, holds only Maya, milder
/// again; the shared 4-1 sits between f-4 and f-5.
/// Every map has a few bosses of its kinds (<see cref="ShipRank.Boss"/>); 4-2 holds all the ubers and nothing else,
/// 4-3 beyond it the strongest bosses. Packs are spread over areas around the middle of the map, clear of the
/// station and of the gates on the edges. f-1 keeps passive Ikarus close to the station for new players.
/// <para>
/// The pirate maps hold only the pirates (Korsar, Turgut, Barbaros and their bosses), stronger from 5-1 to 5-3; 5-3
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
        [MapCatalog.PirateGate] = [(ShipType.Korsar, 14), (ShipType.Turgut, 4), (ShipType.BossKorsar, 1)],
        [MapCatalog.PirateOutpost] = [(ShipType.Korsar, 10), (ShipType.Turgut, 8), (ShipType.Barbaros, 1), (ShipType.BossKorsar, 1), (ShipType.BossTurgut, 1)],
        [MapCatalog.PirateFields] = [(ShipType.Korsar, 12), (ShipType.Turgut, 8), (ShipType.Barbaros, 3), (ShipType.BossTurgut, 1), (ShipType.BossBarbaros, 1)],
    };

    /// <summary>5-3's ore fields: three of them, off the line between its two gates.</summary>
    private static readonly IReadOnlyList<OreFieldConfig> PirateOreFields =
    [
        new(new Vector2(650, 330), Radius: 110, Count: 14, GrowMs: 6000),
        new(new Vector2(1350, 330), Radius: 110, Count: 14, GrowMs: 6000),
        new(new Vector2(1000, 900), Radius: 140, Count: 20, GrowMs: 4000),
    ];

    /// <summary>Where ore grows on a map: only on 5-3.</summary>
    public static IReadOnlyList<OreFieldConfig> OreFieldsFor(MapDefinition map) =>
        map.Id == MapCatalog.PirateFields ? PirateOreFields : [];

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
        var kinds = map.Id switch
        {
            MapCatalog.Crossing => Crossing,
            MapCatalog.UberMap => Ubers,
            MapCatalog.DeepMap => Deep,
            _ when map.Pirate => Pirates[map.Id],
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
