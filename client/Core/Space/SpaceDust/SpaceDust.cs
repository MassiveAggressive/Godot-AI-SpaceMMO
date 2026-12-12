using Godot;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Small glowing dust motes at different depths below the ships, filling the view wherever the camera goes. The
/// motes stay put in the world, so flying past them shows the motion (with parallax); the shader wraps the field
/// around the camera, so it never runs out. Purely visual.
/// </summary>
[GlobalClass]
public partial class SpaceDust : MultiMeshInstance3D
{
    [Export] public Camera3D Camera { get; set; } = null!;
    [Export] public int Count { get; set; } = 9000;
    /// <summary>Side of the square field around the camera, in metres (must cover the view at the widest zoom).</summary>
    [Export] public float FieldSize { get; set; } = 600f;
    /// <summary>Depth range of the motes below the game plane (ships fly at 0).</summary>
    [Export] public float Shallowest { get; set; } = -4f;
    [Export] public float Deepest { get; set; } = -90f;

    private ShaderMaterial? _material;

    public override void _Ready()
    {
        var random = new RandomNumberGenerator { Seed = 7 };
        var multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One },
            InstanceCount = Count,
        };
        for (var i = 0; i < Count; i++)
        {
            var position = new Vector3(random.RandfRange(0f, FieldSize), random.RandfRange(Deepest, Shallowest),
                random.RandfRange(0f, FieldSize));
            multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity, position));
            // A few bright, larger motes among many faint, small ones.
            var bright = random.Randf();
            var brightness = bright > 0.96f ? random.RandfRange(1.4f, 2.0f) : random.RandfRange(0.5f, 1.0f);
            var size = bright > 0.96f ? random.RandfRange(1.3f, 2.0f) : random.RandfRange(0.7f, 1.2f);
            multimesh.SetInstanceCustomData(i, new Color(brightness, 0f, size, random.Randf()));
        }
        Multimesh = multimesh;
        // The motes are moved around the camera in the shader: never cull the field by its starting box.
        CustomAabb = new Aabb(new Vector3(-100_000f, -1_000f, -100_000f), new Vector3(200_000f, 2_000f, 200_000f));
        CastShadow = ShadowCastingSetting.Off;
        _material = MaterialOverride as ShaderMaterial;
        _material?.SetShaderParameter("box_size", new Vector2(FieldSize, FieldSize));
    }

    public override void _Process(double delta)
    {
        if (_material is null || Camera is null) return;
        // Center the field where the camera looks at the game plane, not under the camera itself.
        var from = Camera.GlobalPosition;
        var forward = -Camera.GlobalBasis.Z;
        var focus = forward.Y < -0.01f ? from + forward * (-from.Y / forward.Y) : from;
        _material.SetShaderParameter("center", focus);
    }
}
