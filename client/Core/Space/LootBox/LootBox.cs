using Godot;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A box of materials an NPC left behind for the player (only the killer sees it). It turns and bobs so it stands
/// out; clicking it sends the ship right onto it, where the server lets the player collect it. Built in code: a glowing cube in a faint halo,
/// drawn in two batches shared by all boxes (<see cref="SpaceRenderer"/>).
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

    private InstanceBatch? _cube;
    private InstanceBatch? _glow;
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
        _cube = SpaceRenderer.Current?.Batch(_box, _boxMaterial);
        _glow = SpaceRenderer.Current?.Batch(_halo, _haloMaterial);
        _phase = GD.Randf() * Mathf.Tau;
    }

    public override void _Process(double delta)
    {
        _phase += (float)delta;
        var at = GlobalTransform;
        var cube = new Transform3D(Basis.FromEuler(new Vector3(0.6f, _phase * 1.4f, 0.3f)),
            new Vector3(0f, Mathf.Sin(_phase * 2f) * 0.25f, 0f));
        _cube?.Add(at * cube);
        _glow?.Add(at);
    }
}
