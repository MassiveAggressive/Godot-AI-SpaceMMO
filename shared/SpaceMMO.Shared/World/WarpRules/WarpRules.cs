using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// Warping within a star system: where a ship may go and how long it takes. The client's menu and the server read the
/// same rules (docs/WARP-SISTEMI.md).
/// </summary>
public static class WarpRules
{
    /// <summary>Getting ready in a safe zone (at a tower, a portal or a station)...</summary>
    public const int ShelteredPrepareMs = 2000;
    /// <summary>...and out in the open, where the ship can be shot at meanwhile.</summary>
    public const int OpenPrepareMs = 6000;
    /// <summary>Every hit by an enemy player (never by an NPC) makes getting ready in the open this much longer...</summary>
    public const int HitDelayMs = 1000;
    /// <summary>...up to this much in all.</summary>
    public const int MaxOpenPrepareMs = 12_000;

    /// <summary>The way itself, on neither map: this long, and more for every orbit in between.</summary>
    public const int TravelMs = 3000;
    public const int TravelPerOrbitMs = 1000;

    /// <summary>
    /// Whether a ship on <paramref name="from"/> may warp to <paramref name="to"/>: anywhere in the same star system, the
    /// map it is on included (its other tower). Limits on who may go where belong here.
    /// </summary>
    public static bool CanReach(int from, int to) =>
        MapCatalog.Exists(from) && MapCatalog.Exists(to) && StarSystemCatalog.Of(from) == StarSystemCatalog.Of(to);

    /// <summary>The planets a ship on <paramref name="from"/> can warp to, by their numbers (1-1, 1-2, ...).</summary>
    public static IReadOnlyList<MapDefinition> Planets(int from) =>
        StarSystemCatalog.Of(from).Planets.Order().Select(MapCatalog.Get).ToList();

    /// <summary>A planet's moons, in their order.</summary>
    public static IReadOnlyList<MapDefinition> Moons(int planetId) =>
        MapCatalog.All.Where(map => map.Planet == planetId).ToList();

    /// <summary>How long the ship is on its way.</summary>
    public static int TravelTimeMs(int from, int to)
    {
        var system = StarSystemCatalog.Of(from);
        return TravelMs + TravelPerOrbitMs * Math.Abs(system.OrbitOf(PlanetOf(from)) - system.OrbitOf(PlanetOf(to)));
    }

    /// <summary>
    /// The tower meant by choosing a planet or moon itself: the left one; on the map the ship is on, the farther one.
    /// </summary>
    public static TowerDefinition DefaultTower(MapDefinition map, int currentMap, Vector2 position) =>
        map.Id == currentMap ? map.Towers.MaxBy(tower => Vector2.Distance(tower.Position, position))! : map.Tower(TowerSide.Left);

    /// <summary>The planet a map is, or is a moon of.</summary>
    private static int PlanetOf(int mapId) => MapCatalog.Get(mapId).Planet ?? mapId;
}
