using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// A placeholder explosion: a glowing sphere that swells and fades. Purely visual. Drawn in one batch with all other
/// explosions (<see cref="SpaceRenderer"/>); the color and fading are per instance.
/// </summary>
[GlobalClass]
public partial class Explosion : Node3D
{
    private const float LifetimeSeconds = 0.6f;
    private static readonly SphereMesh BlastMesh = new() { RadialSegments = 24, Rings = 12 };
    private static readonly StandardMaterial3D BlastMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
    };

    private float _size = 1f;
    private float _elapsed;
    private Color _color = new(1f, 0.7f, 0.3f);
    /// <summary>Set for a coloured blast (a slowing mine's blue); null: the fiery orange that fades to red.</summary>
    private Color? _tint;
    private InstanceBatch? _batch;

    public void Play(Vector3 at, float size, Color? tint = null)
    {
        _tint = tint;
        GlobalPosition = at with { Y = 1f };
        _size = size;
        _batch = SpaceRenderer.Current?.Batch(BlastMesh, BlastMaterial);
        Scale = Vector3.One * 0.2f * _size;
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        var t = _elapsed / LifetimeSeconds;
        if (t >= 1f)
        {
            QueueFree();
            return;
        }
        Scale = Vector3.One * _size * (0.2f + 1.3f * Mathf.Sqrt(t));
        _color = _tint is { } tint ? tint with { A = 1f - t } : new Color(1f, 0.75f - 0.45f * t, 0.3f - 0.25f * t, 1f - t);
        _batch?.Add(GlobalTransform, _color);
    }
}
