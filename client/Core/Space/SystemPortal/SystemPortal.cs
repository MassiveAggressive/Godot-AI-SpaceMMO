using System.Linq;
using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The portal to other star systems, in the middle of a system's outermost planet: a wide glowing ring with the names
/// of the systems it leads to. The faint circle marks <see cref="WorldConfig.ShelterRadius"/>: inside it nobody can fire,
/// and J lists the systems to pass to (<see cref="UI.WarpMenu"/>). Like everything that does not move, it sits below the
/// ships' plane (<see cref="Depth"/>), so ships and drones pass over it and never into it.
/// </summary>
[GlobalClass]
public partial class SystemPortal : Node3D
{
    /// <summary>How far below the ships' plane the portal sits: its top (the pylons, ~3.5 m, larger by the ring's scale) stays 3 m under the ships.</summary>
    public const float Depth = 9f;

    private const float SpinDegreesPerSecond = 25f;

    [Export] public Node3D Spinner { get; set; } = null!;
    [Export] public MeshInstance3D RangeRing { get; set; } = null!;
    [Export] public Label3D Label { get; set; } = null!;

    public void Setup(PortalDefinition portal)
    {
        Position = WorldCoords.ToGodot(portal.Position, -Depth);
        Label.Text = $"Portal: {string.Join(", ", portal.Exits.Select(exit => StarSystemCatalog.Of(exit).Name))}";
        WarpTower.SizeRange(RangeRing);
    }

    public override void _Process(double delta) =>
        Spinner.RotateY(Mathf.DegToRad(SpinDegreesPerSecond) * (float)delta);
}
