using System.Numerics;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Fills its area with NPCs on the first update and replaces each one that dies, after a delay. Its NPCs appear and
/// roam only at least <see cref="ShelterClearance"/> from the map's towers and portal, so they do not
/// hang around them; chasing whoever attacked them, they may still come closer.
/// </summary>
public sealed class NpcSpawner(SpawnerConfig config, MapDefinition map)
{
    /// <summary>
    /// How far from a tower or portal NPCs appear and roam: its safe zone plus the largest aggro radius, so even the
    /// edge of their reach stays outside.
    /// </summary>
    public const float ShelterClearance = WorldConfig.ShelterRadius + 90f;
    private const int PointTries = 12;

    private readonly IReadOnlyList<Vector2> _shelters = map.Shelters.ToList();
    private readonly Queue<long> _respawnTimes = new();
    private bool _filled;

    public SpawnerConfig Config { get; } = config;

    public void Update(Map world, long nowMs)
    {
        if (!_filled)
        {
            _filled = true;
            for (var i = 0; i < Config.Count; i++)
                world.SpawnNpc(this, nowMs);
            return;
        }

        while (_respawnTimes.Count > 0 && _respawnTimes.Peek() <= nowMs)
        {
            _respawnTimes.Dequeue();
            world.SpawnNpc(this, nowMs);
        }
    }

    public void OnNpcDied(long nowMs) => _respawnTimes.Enqueue(nowMs + Config.RespawnDelayMs);

    /// <summary>
    /// A uniformly random point in the area, inside the map and at least <see cref="ShelterClearance"/> from every tower and portal.
    /// If the area hardly reaches outside their surroundings, the point is pushed out of them.
    /// </summary>
    public Vector2 RandomPoint(Random random)
    {
        var point = AnyPoint(random);
        for (var i = 1; i < PointTries && NearShelter(point) is not null; i++) point = AnyPoint(random);
        // Pushing out of one's surroundings could land in another's (they are far apart): a few rounds do.
        for (var i = 0; i < 3 && NearShelter(point) is { } shelter; i++)
        {
            var away = point - shelter;
            var direction = away.LengthSquared() > 0.01f ? Vector2.Normalize(away) : Vector2.Normalize(Config.Center - shelter + Vector2.UnitX);
            point = map.Clamp(shelter + direction * (ShelterClearance + 1f));
        }
        return point;
    }

    private Vector2 AnyPoint(Random random)
    {
        var angle = random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(random.NextSingle()) * Config.Radius;
        return map.Clamp(Config.Center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }

    /// <summary>The tower or portal within <see cref="ShelterClearance"/> of <paramref name="point"/>, if any.</summary>
    private Vector2? NearShelter(Vector2 point)
    {
        foreach (var shelter in _shelters)
            if (Vector2.Distance(point, shelter) < ShelterClearance) return shelter;
        return null;
    }
}
