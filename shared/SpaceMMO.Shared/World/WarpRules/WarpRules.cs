namespace SpaceMMO.Shared.World;

/// <summary>
/// Warping within a star system: where a ship may go and how long it takes. The client's menu and the server read the
/// same rules (docs/WARP-SISTEMI.md).
/// </summary>
public static class WarpRules
{
    /// <summary>Getting ready in a safe zone (at a tower, a portal or a station)...</summary>
    public const int ShelteredPrepareMs = 2000;
    /// <summary>...and out in the open, where any damage calls the warp off. The ship is there as soon as it is ready.</summary>
    public const int OpenPrepareMs = 6000;
    /// <summary>Getting ready to pass through a portal; a ship that leaves the portal meanwhile stays.</summary>
    public const int PortalPrepareMs = 3000;

    /// <summary>How long the glow of a ship that has come out goes on.</summary>
    public const int ArrivalMs = 1800;

    /// <summary>
    /// Whether a ship on <paramref name="from"/> may warp to <paramref name="to"/>: anywhere else in the same star
    /// system, but not to the other tower of the map it is on. Limits on who may go where belong here.
    /// </summary>
    public static bool CanReach(int from, int to) =>
        from != to && MapCatalog.Exists(from) && MapCatalog.Exists(to) && StarSystemCatalog.Of(from) == StarSystemCatalog.Of(to);

    /// <summary>The planets a ship on <paramref name="from"/> can warp to, by their numbers (1-1, 1-2, ...).</summary>
    public static IReadOnlyList<MapDefinition> Planets(int from) =>
        StarSystemCatalog.Of(from).Planets.Order().Select(MapCatalog.Get).ToList();

    /// <summary>A planet's moons, in their order.</summary>
    public static IReadOnlyList<MapDefinition> Moons(int planetId) =>
        MapCatalog.All.Where(map => map.Planet == planetId).ToList();
}
