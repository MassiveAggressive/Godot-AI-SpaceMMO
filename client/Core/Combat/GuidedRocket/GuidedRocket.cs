using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Combat;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// A guided rocket flying from the attacker to its target: it leaves at an angle and turns towards the target
/// ship as it flies, at the server's rocket speed (<see cref="CombatMath.RocketSpeed"/>). Purely visual: the hit
/// and its damage come from the server (<c>RocketHitPacket</c>). It burns out on arrival, when the target is gone
/// or after <see cref="CombatMath.RocketLifetimeMs"/>. Its body and flame are drawn in two batches shared by all
/// rockets (<see cref="SpaceRenderer"/>).
/// </summary>
[GlobalClass]
public partial class GuidedRocket : Node3D
{
    private const float Height = 1.2f;
    private const float ArriveDistance = 1.5f;
    /// <summary>How quickly (1/s) the heading swings to the target; the closer, the sharper it turns.</summary>
    private const float Steering = 4f;

    private static Mesh? _bodyMesh;
    private static Mesh? _flameMesh;
    private static StandardMaterial3D? _bodyMaterial;
    private static StandardMaterial3D? _flameMaterial;
    /// <summary>The capsule stands along Y: laid along Z.</summary>
    private static readonly Transform3D BodyPlace = new(Basis.FromEuler(new Vector3(Mathf.Pi / 2f, 0f, 0f)), Vector3.Zero);
    private static readonly Transform3D FlamePlace =
        new(Basis.FromScale(new Vector3(0.8f, 0.8f, 1.6f)), new Vector3(0f, 0f, 1.15f));

    private InstanceBatch? _body;
    private InstanceBatch? _flame;

    private Node3D? _target;
    private Vector3 _lastTargetPosition;
    private Vector3 _velocity;
    private float _elapsed;
    private float _delay;

    /// <summary>
    /// Starts the rocket at <paramref name="origin"/>. <paramref name="side"/> (-1..1) sets which way it leaves
    /// (a salvo fans out); <paramref name="delay"/> holds it back a moment so a salvo leaves one after another.
    /// </summary>
    public void Launch(Vector3 origin, Node3D target, float side, float delay)
    {
        _target = target;
        _delay = delay;
        _lastTargetPosition = target.GlobalPosition with { Y = Height };
        var from = origin with { Y = Height };
        var toward = (_lastTargetPosition - from) with { Y = 0f };
        var forward = toward.LengthSquared() > 0.01f ? toward.Normalized() : Vector3.Forward;
        var sideways = forward.Cross(Vector3.Up) * side;
        _velocity = (forward * 0.6f + sideways).Normalized() * CombatMath.RocketSpeed;
        GlobalPosition = from;
        Visible = delay <= 0f;
        Build();
        Face();
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        if (_delay > 0f)
        {
            _delay -= dt;
            if (_delay > 0f) return;
            Visible = true;
        }
        _elapsed += dt;
        if (_target is not null && IsInstanceValid(_target))
            _lastTargetPosition = _target.GlobalPosition with { Y = Height };
        else if (_elapsed > 0.3f)
        {
            QueueFree(); // the target is gone: nothing to hit
            return;
        }

        var toTarget = _lastTargetPosition - GlobalPosition;
        var distance = toTarget.Length();
        var step = CombatMath.RocketSpeed * dt;
        if (distance <= ArriveDistance + step || _elapsed * 1000f > CombatMath.RocketLifetimeMs)
        {
            QueueFree();
            return;
        }
        // Turn towards the target, harder as it gets close, so it never circles it.
        var want = toTarget / distance * CombatMath.RocketSpeed;
        var sharpness = Steering * (1f + 30f / Mathf.Max(distance, 1f));
        _velocity = _velocity.Lerp(want, 1f - Mathf.Exp(-sharpness * dt)).Normalized() * CombatMath.RocketSpeed;
        GlobalPosition += _velocity * dt;
        Face();
        var at = GlobalTransform;
        _body?.Add(at * BodyPlace);
        _flame?.Add(at * FlamePlace);
    }

    private void Face()
    {
        if (_velocity.LengthSquared() > 0.01f) LookAt(GlobalPosition + _velocity, Vector3.Up);
    }

    /// <summary>A slim body and a glowing exhaust behind it (-Z is forward).</summary>
    private void Build()
    {
        _bodyMesh ??= new CapsuleMesh { Radius = 0.24f, Height = 1.9f, RadialSegments = 8, Rings = 2 };
        _flameMesh ??= new SphereMesh { Radius = 0.42f, Height = 0.84f, RadialSegments = 8, Rings = 4 };
        _bodyMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.85f, 0.88f, 0.92f),
            Metallic = 0.6f,
            Roughness = 0.35f,
            EmissionEnabled = true,
            Emission = new Color(0.5f, 0.55f, 0.6f),
        };
        _flameMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(1f, 0.6f, 0.2f),
        };
        _body = SpaceRenderer.Current?.Batch(_bodyMesh, _bodyMaterial);
        _flame = SpaceRenderer.Current?.Batch(_flameMesh, _flameMaterial);
    }
}
