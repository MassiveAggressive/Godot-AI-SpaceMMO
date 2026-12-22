using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The base station, placed where the shared map constants say. The faint ring on the ground marks its radius:
/// inside it the shop and hangar open and nobody can fire. Like everything that does not move, it sits below the
/// ships' plane (<see cref="Depth"/>), so ships and drones pass over it and never into it.
/// </summary>
[GlobalClass]
public partial class Station : Node3D
{
    /// <summary>How far below the ships' plane the station sits: its top (the spire, 10 m) stays 3 m under the ships.</summary>
    public const float Depth = 13f;

    [Export] public MeshInstance3D SafeZoneRing { get; set; } = null!;

    public override void _Ready()
    {
        if (SafeZoneRing.Mesh is TorusMesh ring)
        {
            ring.OuterRadius = WorldConfig.StationRadius + 0.6f;
            ring.InnerRadius = WorldConfig.StationRadius - 0.6f;
        }
    }

    /// <summary>Puts it where the map has its station, or hides it if the map has none.</summary>
    public void Place(MapDefinition map)
    {
        Position = WorldCoords.ToGodot(map.StationPosition, -Depth);
        Visible = map.HasStation;
    }
}
