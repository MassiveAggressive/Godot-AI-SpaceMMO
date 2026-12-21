using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// Values every map shares; the maps themselves are in <see cref="MapCatalog"/>. Ship values are in
/// <c>Gameplay.ShipCatalog</c>. Game units are meters; the game plane (x, y) is Godot's (x, 0, y).
/// </summary>
public static class WorldConfig
{
    public const float MapWidth = 2000f;
    public const float MapHeight = 1200f;

    /// <summary>How long a destroyed player waits before coming back at a station.</summary>
    public const int PlayerRespawnDelayMs = 5000;

    public static readonly Vector2 SpawnCenter = new(MapWidth / 2f, MapHeight / 2f);
    public const float SpawnRadius = 40f;

    /// <summary>
    /// Where a map's base station is, if it has one (<see cref="MapDefinition.HasStation"/>): shop and hangar work
    /// within <see cref="StationRadius"/>, which is also a safe zone (no firing in or out, aggressive NPCs leave
    /// players there alone).
    /// </summary>
    public static readonly Vector2 StationPosition = SpawnCenter;
    public const float StationRadius = 70f;

    /// <summary>A ship this close to a jump gate may use it.</summary>
    public const float GateRange = 60f;
    /// <summary>A ship that has just come onto a map (through a gate, or any other way) may use a gate only this long (ms) later.</summary>
    public const int GateCooldownMs = 5000;

    public static Vector2 ClampToMap(Vector2 point) =>
        new(Math.Clamp(point.X, 0f, MapWidth), Math.Clamp(point.Y, 0f, MapHeight));

    /// <summary>
    /// Ships may fly past the map's edges as far as they like, into the radiation zone: a player or a pet there takes <see cref="RadiationDamageShare"/>
    /// of its hull every <see cref="RadiationDamageEveryMs"/>, the first <see cref="RadiationGraceMs"/> after it went in
    /// (see <see cref="IsOnMap"/>).
    /// </summary>
    public const int RadiationGraceMs = 3000;
    public const int RadiationDamageEveryMs = 1000;
    public const float RadiationDamageShare = 0.05f;

    /// <summary>Whether the point is within the map's edges (outside them is the radiation zone).</summary>
    public static bool IsOnMap(Vector2 point) =>
        point.X >= 0f && point.X <= MapWidth && point.Y >= 0f && point.Y <= MapHeight;

    /// <summary>A uniformly random point within <see cref="SpawnRadius"/> of the spawn center (the station).</summary>
    public static Vector2 RandomSpawnPoint(Random random)
    {
        var angle = random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(random.NextSingle()) * SpawnRadius;
        return ClampToMap(SpawnCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }
}
