using System.Numerics;

namespace SpaceMMO.Shared.World;

/// <summary>
/// The portal of a star system, in the middle of its outermost planet: a ship within
/// <see cref="WorldConfig.ShelterRadius"/> of it may pass to any of the neighbouring systems, coming out of that system's
/// portal. The place is safe like a tower's. Nothing warps to a portal.
/// </summary>
/// <param name="Exits">The maps with the neighbouring systems' portals.</param>
public sealed record PortalDefinition(int MapId, Vector2 Position, IReadOnlyList<int> Exits);
