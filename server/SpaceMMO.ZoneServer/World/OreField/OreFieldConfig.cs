using System.Numerics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// An area where ore crystals grow: up to <paramref name="Count"/> at once, within <paramref name="Radius"/> of
/// <paramref name="Center"/>, a new one every <paramref name="GrowMs"/> while there are fewer.
/// </summary>
public sealed record OreFieldConfig(Vector2 Center, float Radius, int Count, int GrowMs);
