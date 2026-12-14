using Godot;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A box of materials an NPC left behind for the player (only the killer sees it). It turns and bobs so it stands
/// out; clicking it sends the ship right onto it, where the server lets the player collect it. Built in code: a glowing cube in a faint halo.
/// </summary>
[GlobalClass]
public partial class LootBox : Node3D
{
    private const float Size = 1.6f;
    private static readonly Color BoxColor = new(0.35f, 1f, 0.7f);
    private static Mesh? _box;
    private static Mesh? _halo;
    private static StandardMaterial3D? _boxMaterial;
    private static StandardMaterial3D? _haloMaterial;

    private MeshInstance3D _cube = null!;
    private float _phase;

    /// <summary>
    /// How far below the ships' plane collectables are shown: the ship goes to the exact point and seems to take the
    /// box from below it.
    /// </summary>
    public const float Depth = 9f;

    public int LootId { get; set; }
    /// <summary>Where it lies, in game coordinates.</summary>
    public GameVector GamePosition { get; set; }

    public override void _Ready()
    {
        _box ??= new BoxMesh { Size = Vector3.One * Size };
        _halo ??= new SphereMesh { Radius = Size * 1.3f, Height = Size * 2.6f, RadialSegments = 16, Rings = 8 };
        _boxMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = BoxColor,
            Metallic = 0.4f,
            Roughness = 0.3f,
            EmissionEnabled = true,
            Emission = BoxColor,
            EmissionEnergyMultiplier = 1.4f,
        };
        _haloMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = BoxColor with { A = 0.12f },
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Front,
        };
        _cube = new MeshInstance3D { Mesh = _box, MaterialOverride = _boxMaterial };
        AddChild(_cube);
        AddChild(new MeshInstance3D { Mesh = _halo, MaterialOverride = _haloMaterial });
        _phase = GD.Randf() * Mathf.Tau;
    }

    public override void _Process(double delta)
    {
        _phase += (float)delta;
        _cube.Rotation = new Vector3(0.6f, _phase * 1.4f, 0.3f);
        _cube.Position = new Vector3(0f, Mathf.Sin(_phase * 2f) * 0.25f, 0f);
    }
}
