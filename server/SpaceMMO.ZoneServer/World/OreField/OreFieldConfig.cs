using System.Numerics;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// An area where ore crystals grow: up to <paramref name="Count"/> at once, within <paramref name="Radius"/> of
/// <paramref name="Center"/>, a new one every <paramref name="GrowMs"/> while there are fewer; of
/// <paramref name="Crystals"/> by their weights (null: all crystals by <see cref="MaterialCatalog.RollCrystal(Random)"/>).
/// <paramref name="Rocks"/>: asteroids to mine instead of loose pieces to pick up.
/// </summary>
public sealed record OreFieldConfig(Vector2 Center, float Radius, int Count, int GrowMs,
    IReadOnlyList<(MaterialType Type, int Weight)>? Crystals = null, bool Rocks = false);
