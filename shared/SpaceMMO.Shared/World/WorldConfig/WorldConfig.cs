using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// Map and movement constants until maps and ships get their own definitions (Phases 5 and 6).
/// Game units are meters; the game plane (x, y) is Godot's (x, 0, y).
/// </summary>
public static class WorldConfig
{
    public const float MapWidth = 2000f;
    public const float MapHeight = 1200f;

    /// <summary>Meters per second.</summary>
    public const float DefaultShipSpeed = 30f;

    public static readonly Vector2 SpawnCenter = new(MapWidth / 2f, MapHeight / 2f);
    public const float SpawnRadius = 40f;

    public static Vector2 ClampToMap(Vector2 point) =>
        new(Math.Clamp(point.X, 0f, MapWidth), Math.Clamp(point.Y, 0f, MapHeight));
}
