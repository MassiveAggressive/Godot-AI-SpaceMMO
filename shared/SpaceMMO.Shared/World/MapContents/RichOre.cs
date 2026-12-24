using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.World;

/// <summary>
/// Rich ore fields of a map, one at a time: between <paramref name="MinPauseMs"/> and <paramref name="MaxPauseMs"/>
/// after the last one went, a field of <paramref name="Count"/> <paramref name="Crystals"/> (by their weights) and <paramref name="Rocks"/> asteroids of them turns up at a
/// random place. It never grows back: it goes when it is empty or after <paramref name="LifetimeMs"/>.
/// </summary>
public sealed record RichOre(int MinPauseMs, int MaxPauseMs, int LifetimeMs, float Radius, int Count,
    IReadOnlyList<(MaterialType Type, int Weight)> Crystals, int Rocks = 0);
