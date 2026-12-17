using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// A hit on a shield: a flattened, glowing patch on the side of the ship the shot came from, as if it passed through
/// a shield bubble there, that swells a little and fades. It stays on that side of the ship while it moves. Purely
/// visual; drawn in one batch with all other flashes (<see cref="SpaceRenderer"/>), color and fading per instance.
/// </summary>
[GlobalClass]
public partial class ShieldFlash : Node3D
{
    private const float LifetimeSeconds = 0.35f;
    private const float Height = 1f;
    private static readonly Color FlashColor = new(0.45f, 0.75f, 1f);
    private static readonly SphereMesh PatchMesh = new() { Radius = 1f, Height = 2f, RadialSegments = 20, Rings = 10 };
    private static readonly StandardMaterial3D PatchMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
    };

    private Node3D? _ship;
    private Vector3 _direction = Vector3.Forward;
    private float _radius = 4.5f;
    private Vector3 _lastShipPosition;
    private float _elapsed;
    private InstanceBatch? _batch;

    /// <summary>
    /// Flashes the shield of <paramref name="ship"/> (about <paramref name="radius"/> m across) on the side facing
    /// <paramref name="from"/>, where the shot came from.
    /// </summary>
    public void Play(Node3D ship, float radius, Vector3 from)
    {
        _ship = ship;
        _radius = radius;
        _lastShipPosition = ship.GlobalPosition;
        var direction = (from - ship.GlobalPosition) with { Y = 0f };
        _direction = direction.LengthSquared() > 0.01f ? direction.Normalized() : Vector3.Forward;
        _batch = SpaceRenderer.Current?.Batch(PatchMesh, PatchMaterial);
        Place(0f);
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
        if (_ship is not null && IsInstanceValid(_ship)) _lastShipPosition = _ship.GlobalPosition;
        Place(t);
        var fade = (1f - t) * (1f - t);
        _batch?.Add(GlobalTransform, FlashColor with { A = 0.85f * fade });
    }

    /// <summary>On the shield's edge towards the shot: wide across, thin along the shot's line, swelling as it fades.</summary>
    private void Place(float t)
    {
        var size = _radius * (0.55f + 0.25f * t);
        var basis = Basis.LookingAt(_direction, Vector3.Up) * Basis.FromScale(new Vector3(size, size * 0.7f, size * 0.22f));
        GlobalTransform = new Transform3D(basis, _lastShipPosition with { Y = Height } + _direction * _radius * 0.95f);
    }
}
