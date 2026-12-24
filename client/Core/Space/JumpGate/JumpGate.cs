using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A jump gate on the map: a glowing ring with the name of the map it leads to, and of its star system if it
/// is another one, or what kind of moon it is. The faint circle on the ground marks
/// <see cref="WorldConfig.GateRange"/>: inside it the HUD offers the jump. Like everything that does not move, it sits
/// below the ships' plane (<see cref="Depth"/>), so ships and drones pass over it and never into it.
/// <para>An exit-only gate (the far end of a one-way link) is dimmed and says where ships come from; it cannot be
/// jumped through.</para>
/// </summary>
[GlobalClass]
public partial class JumpGate : Node3D
{
    /// <summary>How far below the ships' plane the gate sits: its top (the pylons, ~3.5 m) stays 3 m under the ships.</summary>
    public const float Depth = 7f;

    private const float SpinDegreesPerSecond = 40f;

    [Export] public Node3D Spinner { get; set; } = null!;
    [Export] public MeshInstance3D RangeRing { get; set; } = null!;
    [Export] public Label3D Label { get; set; } = null!;

    public GateDefinition? Gate { get; private set; }

    public void Setup(int mapId, GateDefinition gate)
    {
        Gate = gate;
        Name = $"Gate{gate.Id}";
        Position = WorldCoords.ToGodot(gate.Position, -Depth);
        var other = MapCatalog.Get(gate.TargetMapId).Name;
        if (StarSystemCatalog.LeavesSystem(mapId, gate)) other += $" · {StarSystemCatalog.Of(gate.TargetMapId).Name}";
        if (MapCatalog.Get(gate.TargetMapId) is { IsMoon: true } moon) other += $" · {MapCatalog.MoonTitle(moon)}";
        Label.Text = gate.ExitOnly ? $"Çıkış ({other} yönünden)" : $"Kapı: {other}";
        if (gate.ExitOnly)
        {
            Label.Modulate = Label.Modulate.Darkened(0.4f);
            Spinner.Scale = Vector3.One * 0.8f;
            RangeRing.Visible = false; // nothing to do in range of it
        }
        if (RangeRing.Mesh is TorusMesh ring)
        {
            ring.OuterRadius = WorldConfig.GateRange + 0.5f;
            ring.InnerRadius = WorldConfig.GateRange - 0.5f;
        }
    }

    public override void _Process(double delta) =>
        Spinner.RotateY(Mathf.DegToRad(SpinDegreesPerSecond) * (float)delta);
}
