using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// Map constants until maps get their own definitions (Phase 6). Ship values are in <c>Gameplay.ShipCatalog</c>.
/// Game units are meters; the game plane (x, y) is Godot's (x, 0, y).
/// </summary>
public static class WorldConfig
{
    public const float MapWidth = 2000f;
    public const float MapHeight = 1200f;

    /// <summary>How long a destroyed player waits before coming back at the station.</summary>
    public const int PlayerRespawnDelayMs = 5000;

    public static readonly Vector2 SpawnCenter = new(MapWidth / 2f, MapHeight / 2f);
    public const float SpawnRadius = 40f;

    /// <summary>
    /// The base station at the spawn point: shop and hangar work within <see cref="StationRadius"/>, which is also
    /// a safe zone (no firing in or out, aggressive NPCs leave players there alone).
    /// </summary>
    public static readonly Vector2 StationPosition = SpawnCenter;
    public const float StationRadius = 70f;

    public static bool IsAtStation(Vector2 point) => Vector2.Distance(point, StationPosition) <= StationRadius;

    public static Vector2 ClampToMap(Vector2 point) =>
        new(Math.Clamp(point.X, 0f, MapWidth), Math.Clamp(point.Y, 0f, MapHeight));
}
