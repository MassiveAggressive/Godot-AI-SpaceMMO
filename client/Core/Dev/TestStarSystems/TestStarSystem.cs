using Godot;
using SpaceMMO.Client.UI;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Dev;

/// <summary>One of the <see cref="TestStarSystems"/> with its only planet.</summary>
/// <param name="Place">On the star chart, in the units of its layout.</param>
/// <param name="StarRadius">In kilometres, as is <paramref name="PlanetRadius"/>.</param>
/// <param name="Angle">Where the planet is on its orbit, in degrees.</param>
public sealed record TestStarSystem(StarSystemDefinition System, Vector2 Place, Color Light, double StarRadius,
    MapDefinition Planet, float Au, float Angle, double PlanetRadius, StarSurface Surface, Color Color, Color? Ring);
