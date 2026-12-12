using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>The map floor: a grid just below the ships, so movement reads clearly, with the map border marked.</summary>
[GlobalClass]
public partial class SpaceGrid : MeshInstance3D
{
    private const float Depth = -1.5f;

    public override void _Ready()
    {
        Mesh = new PlaneMesh { Size = new Vector2(WorldConfig.MapWidth, WorldConfig.MapHeight) };
        Position = new Vector3(WorldConfig.MapWidth / 2f, Depth, WorldConfig.MapHeight / 2f);
        (MaterialOverride as ShaderMaterial)?.SetShaderParameter("map_size",
            new Vector2(WorldConfig.MapWidth, WorldConfig.MapHeight));
    }
}
