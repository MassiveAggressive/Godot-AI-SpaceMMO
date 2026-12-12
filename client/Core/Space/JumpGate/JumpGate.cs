using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A jump gate on the map: a glowing ring with the name of the map it leads to. The faint circle on the ground marks
/// <see cref="WorldConfig.GateRange"/>: inside it the HUD offers the jump.
/// </summary>
[GlobalClass]
public partial class JumpGate : Node3D
{
    private const float SpinDegreesPerSecond = 40f;

    [Export] public Node3D Spinner { get; set; } = null!;
    [Export] public MeshInstance3D RangeRing { get; set; } = null!;
    [Export] public Label3D Label { get; set; } = null!;

    public GateDefinition? Gate { get; private set; }

    public void Setup(GateDefinition gate)
    {
        Gate = gate;
        Name = $"Gate{gate.Id}";
        Position = WorldCoords.ToGodot(gate.Position);
        Label.Text = $"Kapı: {MapCatalog.Get(gate.TargetMapId).Name}";
        if (RangeRing.Mesh is TorusMesh ring)
        {
            ring.OuterRadius = WorldConfig.GateRange + 0.5f;
            ring.InnerRadius = WorldConfig.GateRange - 0.5f;
        }
    }

    public override void _Process(double delta) =>
        Spinner.RotateY(Mathf.DegToRad(SpinDegreesPerSecond) * (float)delta);
}
