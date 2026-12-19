using System.Numerics;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.World;

/// <summary>
/// A round region of a map where ore crystals grow: up to <paramref name="Count"/> at a time, another every
/// <paramref name="GrowMs"/>, of the <paramref name="Crystals"/> by their weights.
/// </summary>
public sealed record OreRegion(Vector2 Center, float Radius, int Count, int GrowMs,
    IReadOnlyList<(MaterialType Type, int Weight)> Crystals);
