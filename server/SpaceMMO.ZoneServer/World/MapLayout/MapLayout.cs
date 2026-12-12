using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// NPC areas of each map (<see cref="MapCatalog"/>). The home maps share one layout: passive Drifters near the
/// station at (1000, 600) for new players, just outside its safe zone, and aggressive Marauders in the far corners,
/// away from the gate at (1880, 600). The frontier is rougher: Marauder packs across the middle, fewer Drifters,
/// and quiet ground around its gates.
/// </summary>
public static class MapLayout
{
    public static readonly IReadOnlyList<SpawnerConfig> HomeSpawners =
    [
        new(ShipType.Drifter, new Vector2(1250, 600), Radius: 160, Count: 10, RespawnDelayMs: 8000),
        new(ShipType.Drifter, new Vector2(780, 470), Radius: 180, Count: 6, RespawnDelayMs: 8000),
        new(ShipType.Marauder, new Vector2(1650, 250), Radius: 180, Count: 4, RespawnDelayMs: 15_000),
        new(ShipType.Marauder, new Vector2(420, 900), Radius: 200, Count: 3, RespawnDelayMs: 15_000),
    ];

    public static readonly IReadOnlyList<SpawnerConfig> FrontierSpawners =
    [
        new(ShipType.Marauder, new Vector2(1000, 600), Radius: 220, Count: 8, RespawnDelayMs: 12_000),
        new(ShipType.Marauder, new Vector2(700, 250), Radius: 150, Count: 4, RespawnDelayMs: 12_000),
        new(ShipType.Marauder, new Vector2(1300, 950), Radius: 150, Count: 4, RespawnDelayMs: 12_000),
        new(ShipType.Drifter, new Vector2(500, 600), Radius: 150, Count: 6, RespawnDelayMs: 8000),
        new(ShipType.Drifter, new Vector2(1500, 300), Radius: 150, Count: 6, RespawnDelayMs: 8000),
    ];

    public static IReadOnlyList<SpawnerConfig> For(MapDefinition map) =>
        map.Id == MapCatalog.Frontier ? FrontierSpawners : HomeSpawners;
}
