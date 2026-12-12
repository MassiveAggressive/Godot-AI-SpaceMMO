using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The base station, placed where the shared map constants say. The faint ring on the ground marks its radius:
/// inside it the shop and hangar open and nobody can fire.
/// </summary>
[GlobalClass]
public partial class Station : Node3D
{
    [Export] public MeshInstance3D SafeZoneRing { get; set; } = null!;

    public override void _Ready()
    {
        Position = WorldCoords.ToGodot(WorldConfig.StationPosition);
        if (SafeZoneRing.Mesh is TorusMesh ring)
        {
            ring.OuterRadius = WorldConfig.StationRadius + 0.6f;
            ring.InnerRadius = WorldConfig.StationRadius - 0.6f;
        }
    }
}
