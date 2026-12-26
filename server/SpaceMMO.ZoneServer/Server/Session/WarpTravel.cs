using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>A pilot's warp under way: where it comes out and when (server time), and the tower to put it at if that map closed meanwhile.</summary>
internal sealed record WarpTravel(TowerDefinition Target, long EndsMs, TowerDefinition Back);
