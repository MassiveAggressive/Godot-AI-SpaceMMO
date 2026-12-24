using System.Numerics;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// An ore field on a map (<see cref="OreFieldConfig"/>): full when the map starts, then it grows a new crystal every
/// <see cref="OreFieldConfig.GrowMs"/> while some are missing.
/// </summary>
public sealed class OreField(OreFieldConfig config, MapDefinition map)
{
    public OreFieldConfig Config { get; } = config;

    /// <summary>Crystals lying in it now.</summary>
    public int Lying { get; internal set; }

    /// <summary>When the next crystal grows (-1: the field has not been filled yet).</summary>
    internal long NextGrowMs { get; set; } = -1;

    /// <summary>A uniformly random point in the field.</summary>
    public Vector2 RandomPoint(Random random)
    {
        var angle = random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(random.NextSingle()) * Config.Radius;
        return map.Clamp(Config.Center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }
}
