using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.EconomySim;

/// <summary>How long flights over several maps take: straight from gate to gate, the quickest way.</summary>
internal static class Travel
{
    /// <summary>Pressing the key and the other map appearing.</summary>
    private const double JumpSeconds = 1.5;

    /// <summary>From a place to a station of the pilot's own faction (any of them), or to another map.</summary>
    /// <param name="to">The map to reach; null: a station.</param>
    /// <returns>Seconds, and where the ship then is.</returns>
    public static (double Seconds, int Map, Vector2 At) Route(int from, Vector2 at, float speed, int? to)
    {
        var queue = new PriorityQueue<(int Map, Vector2 At), double>();
        var seen = new HashSet<(int, Vector2)>();
        queue.Enqueue((from, at), 0);
        while (queue.TryDequeue(out var here, out var seconds))
        {
            if (!seen.Add(here)) continue;
            var map = MapCatalog.Get(here.Map);
            if (to == map.Id || (to is null && here.At == map.StationPosition && IsBase(map))) return (seconds, here.Map, here.At);
            if (to is null && IsBase(map)) queue.Enqueue((map.Id, map.StationPosition), seconds + Fly(here.At, map.StationPosition));
            foreach (var gate in map.Gates.Where(gate => !gate.ExitOnly))
                queue.Enqueue(MapCatalog.Arrival(gate), seconds + Math.Max(Fly(here.At, gate.Position), WorldConfig.GateCooldownMs / 1000.0) + JumpSeconds);
        }
        throw new InvalidOperationException($"No way from {from}");

        double Fly(Vector2 a, Vector2 b) => Vector2.Distance(a, b) / speed;
    }

    /// <summary>The pilots of the simulation are Helion's.</summary>
    private static bool IsBase(MapDefinition map) => map is { HasStation: true, Owner: Faction.Helion };

    /// <summary>The gate the quickest way to a station leads through.</summary>
    public static GateDefinition GateHome(MapDefinition map, Vector2 at, float speed) =>
        map.Gates.Where(gate => !gate.ExitOnly).MinBy(gate =>
        {
            var (next, arrival) = MapCatalog.Arrival(gate);
            return Vector2.Distance(at, gate.Position) / speed + Route(next, arrival, speed, null).Seconds;
        })!;
}
