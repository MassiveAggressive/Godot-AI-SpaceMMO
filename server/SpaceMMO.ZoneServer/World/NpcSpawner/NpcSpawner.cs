using System.Numerics;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Fills its area with NPCs on the first update and replaces each one that dies, after a delay. Its NPCs appear and
/// roam only at least <see cref="GateClearance"/> from the map's jump gates (<paramref name="gates"/>), so they do not
/// hang around them; chasing whoever attacked them, they may still come closer.
/// </summary>
public sealed class NpcSpawner(SpawnerConfig config, IReadOnlyList<Vector2>? gates = null)
{
    /// <summary>
    /// How far from a gate NPCs appear and roam: the gate's range plus the largest aggro radius, so even the
    /// edge of their reach stays outside the gate.
    /// </summary>
    public const float GateClearance = WorldConfig.GateRange + 90f;
    private const int PointTries = 12;

    private readonly IReadOnlyList<Vector2> _gates = gates ?? [];
    private readonly Queue<long> _respawnTimes = new();
    private bool _filled;

    public SpawnerConfig Config { get; } = config;

    public void Update(Map map, long nowMs)
    {
        if (!_filled)
        {
            _filled = true;
            for (var i = 0; i < Config.Count; i++)
                map.SpawnNpc(this, nowMs);
            return;
        }

        while (_respawnTimes.Count > 0 && _respawnTimes.Peek() <= nowMs)
        {
            _respawnTimes.Dequeue();
            map.SpawnNpc(this, nowMs);
        }
    }

    public void OnNpcDied(long nowMs) => _respawnTimes.Enqueue(nowMs + Config.RespawnDelayMs);

    /// <summary>
    /// A uniformly random point in the area, inside the map and at least <see cref="GateClearance"/> from every gate.
    /// If the area hardly reaches outside the gates' surroundings, the point is pushed out of them.
    /// </summary>
    public Vector2 RandomPoint(Random random)
    {
        var point = AnyPoint(random);
        for (var i = 1; i < PointTries && NearGate(point) is not null; i++) point = AnyPoint(random);
        // Pushing out of one gate's surroundings could land in another's (gates are far apart): a few rounds do.
        for (var i = 0; i < 3 && NearGate(point) is { } gate; i++)
        {
            var away = point - gate;
            var direction = away.LengthSquared() > 0.01f ? Vector2.Normalize(away) : Vector2.Normalize(Config.Center - gate + Vector2.UnitX);
            point = WorldConfig.ClampToMap(gate + direction * (GateClearance + 1f));
        }
        return point;
    }

    private Vector2 AnyPoint(Random random)
    {
        var angle = random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(random.NextSingle()) * Config.Radius;
        return WorldConfig.ClampToMap(Config.Center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }

    /// <summary>The gate within <see cref="GateClearance"/> of <paramref name="point"/>, if any.</summary>
    private Vector2? NearGate(Vector2 point)
    {
        foreach (var gate in _gates)
            if (Vector2.Distance(point, gate) < GateClearance) return gate;
        return null;
    }
}
