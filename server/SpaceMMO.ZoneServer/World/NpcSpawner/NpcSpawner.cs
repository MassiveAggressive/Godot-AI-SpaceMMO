using System.Numerics;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>Fills its area with NPCs on the first update and replaces each one that dies, after a delay.</summary>
public sealed class NpcSpawner(SpawnerConfig config)
{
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

    /// <summary>A uniformly random point in the area, inside the map.</summary>
    public Vector2 RandomPoint(Random random)
    {
        var angle = random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(random.NextSingle()) * Config.Radius;
        return WorldConfig.ClampToMap(Config.Center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }
}
