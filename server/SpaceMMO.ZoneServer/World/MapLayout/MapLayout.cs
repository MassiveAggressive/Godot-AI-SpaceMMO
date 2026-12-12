using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// NPC areas of the single map, until maps get their own definitions (Phase 6). Passive Drifters live near the
/// station at the spawn point (1000, 600) for new players, just outside its safe zone; aggressive Marauders keep
/// to the far corners.
/// </summary>
public static class MapLayout
{
    public static readonly IReadOnlyList<SpawnerConfig> DefaultSpawners =
    [
        new(ShipType.Drifter, new Vector2(1250, 600), Radius: 160, Count: 10, RespawnDelayMs: 8000),
        new(ShipType.Drifter, new Vector2(780, 470), Radius: 180, Count: 6, RespawnDelayMs: 8000),
        new(ShipType.Marauder, new Vector2(1650, 330), Radius: 200, Count: 4, RespawnDelayMs: 15_000),
        new(ShipType.Marauder, new Vector2(420, 900), Radius: 200, Count: 3, RespawnDelayMs: 15_000),
    ];
}
