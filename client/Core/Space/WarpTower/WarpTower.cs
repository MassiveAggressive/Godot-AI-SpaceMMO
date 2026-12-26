using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// One of a map's two warp towers: a mast with a lit head and a slowly turning ring, named "Sol kule" or "Sağ kule". The
/// faint circle marks <see cref="WorldConfig.ShelterRadius"/>: inside it nobody can fire and a warp is ready sooner. Like
/// everything that does not move, it sits below the ships' plane (<see cref="Depth"/>), so ships pass over it.
/// </summary>
[GlobalClass]
public partial class WarpTower : Node3D
{
    /// <summary>How far below the ships' plane the tower stands: its top (8 m) stays 3 m under the ships.</summary>
    public const float Depth = 11f;

    private const float SpinDegreesPerSecond = 30f;

    [Export] public Node3D Spinner { get; set; } = null!;
    [Export] public MeshInstance3D RangeRing { get; set; } = null!;
    [Export] public Label3D Label { get; set; } = null!;

    public void Setup(TowerDefinition tower)
    {
        Name = $"Tower{tower.Side}";
        Position = WorldCoords.ToGodot(tower.Position, -Depth);
        Label.Text = tower.Name;
        SizeRange(RangeRing);
    }

    /// <summary>Makes the circle on the ground (a torus) as wide as the safe zone.</summary>
    internal static void SizeRange(MeshInstance3D range)
    {
        if (range.Mesh is not TorusMesh ring) return;
        ring.OuterRadius = WorldConfig.ShelterRadius + 0.5f;
        ring.InnerRadius = WorldConfig.ShelterRadius - 0.5f;
    }

    public override void _Process(double delta) =>
        Spinner.RotateY(Mathf.DegToRad(SpinDegreesPerSecond) * (float)delta);
}
