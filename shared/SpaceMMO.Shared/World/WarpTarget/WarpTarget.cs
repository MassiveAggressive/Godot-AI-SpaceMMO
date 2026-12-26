using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// Where a ship that gets ready to leave its map goes to: a tower of a planet or moon of its star system, or
/// (<paramref name="Tower"/> null) through the portal it is at, to the portal of a neighbouring system on
/// <paramref name="MapId"/>.
/// </summary>
public readonly record struct WarpTarget(int MapId, TowerSide? Tower)
{
    public bool ThroughPortal => Tower is null;

    /// <summary>Where the ship comes out.</summary>
    public Vector2 Position => Tower is { } side ? MapCatalog.Get(MapId).Tower(side).Position : MapCatalog.Get(MapId).Portal!.Position;
}
