using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.EconomySim;

/// <summary>
/// How long it takes to get to another map, the quickest way: warps within a star system (<see cref="WarpRules"/>), flying
/// to the portal in the middle of its outermost planet to leave it.
/// </summary>
internal static class Travel
{
    /// <summary>Choosing where to and the other map appearing.</summary>
    private const double CommandSeconds = 1.5;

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
            foreach (var tower in map.Towers) queue.Enqueue((map.Id, tower.Position), seconds + Fly(here.At, tower.Position));
            if (map.Portal is { } portal)
            {
                var atPortal = seconds + Math.Max(Fly(here.At, portal.Position), WorldConfig.PortalCooldownMs / 1000.0);
                foreach (var exit in portal.Exits)
                    queue.Enqueue((exit, MapCatalog.Get(exit).Portal!.Position), atPortal + CommandSeconds);
            }
            var prepare = map.IsSheltered(here.At) ? WarpRules.ShelteredPrepareMs : WarpRules.OpenPrepareMs;
            foreach (var target in MapCatalog.All.Where(other => WarpRules.CanReach(map.Id, other.Id)))
            foreach (var tower in target.Towers)
                queue.Enqueue((target.Id, tower.Position),
                    seconds + CommandSeconds + (prepare + WarpRules.TravelTimeMs(map.Id, target.Id)) / 1000.0);
        }
        throw new InvalidOperationException($"No way from {from}");

        double Fly(Vector2 a, Vector2 b) => Vector2.Distance(a, b) / speed;
    }

    /// <summary>The pilots of the simulation are Helion's.</summary>
    private static bool IsBase(MapDefinition map) => map is { HasStation: true, Owner: Faction.Helion };
}
