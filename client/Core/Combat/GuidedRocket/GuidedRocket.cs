using System;
using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Combat;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// A guided rocket flying from the attacker to its target: it leaves at its launch angle (to the right, the left or
/// straight ahead) and slowly turns towards the target ship, the way the server flies it (<see cref="RocketFlight"/>).
/// Purely visual: the hit
/// and its damage come from the server (<c>RocketHitPacket</c>). It burns out on arrival or after
/// <see cref="CombatMath.RocketLifetimeMs"/>; if the target is gone (destroyed, out of sight) it flies on to where the
/// target was last seen and blows up there (<c>onFizzle</c>) instead of vanishing in mid-air. Its body and flame are drawn in two batches shared by all
/// rockets (<see cref="SpaceRenderer"/>).
/// </summary>
[GlobalClass]
public partial class GuidedRocket : Node3D
{
    private const float Height = 1.2f;
    private const float ArriveDistance = 1.5f;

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

    private Node3D? _attacker;
    private Node3D? _target;
    private float _angle;
    private Vector3 _lastTargetPosition;
    private Vector3 _velocity;
    /// <summary>Where it is and where it heads, in the game's plane (as the server flies it).</summary>
    private GameVector _position;
    private GameVector _heading;
    private float _elapsed;
    private float _delay;
    private Action<Vector3>? _onFizzle;

    /// <summary>
    /// Starts the rocket from <paramref name="attacker"/>, leaving <paramref name="angle"/> degrees off the line to the
    /// target (<see cref="RocketFlight.LaunchAngle"/>); <paramref name="delay"/> holds it back a moment so a salvo
    /// leaves one after another, each from where the ship is by then.
    /// </summary>
    /// <param name="onFizzle">Runs where the rocket ends without its target (gone before the rocket got there).</param>
    public void Launch(Node3D attacker, Node3D target, float angle, float delay, Action<Vector3>? onFizzle = null)
    {
        _attacker = attacker;
        _target = target;
        _angle = angle;
        _onFizzle = onFizzle;
        _delay = delay;
        _lastTargetPosition = target.GlobalPosition with { Y = Height };
        GlobalPosition = attacker.GlobalPosition with { Y = Height };
        Visible = false;
        Build();
        if (delay <= 0f) Leave();
    }

    /// <summary>It leaves its launcher: from where the ship is now (or last was, if it is gone).</summary>
    private void Leave()
    {
        _attacker = null;
        _position = new GameVector(GlobalPosition.X, GlobalPosition.Z);
        _heading = RocketFlight.LaunchHeading(_position, new GameVector(_lastTargetPosition.X, _lastTargetPosition.Z), _angle);
        _velocity = new Vector3(_heading.X, 0f, _heading.Y);
        Visible = true;
        Face();
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        var targetGone = _target is null || !IsInstanceValid(_target);
        if (!targetGone)
            _lastTargetPosition = _target!.GlobalPosition with { Y = Height };
        if (_delay > 0f)
        {
            if (_attacker is not null && IsInstanceValid(_attacker)) GlobalPosition = _attacker.GlobalPosition with { Y = Height };
            _delay -= dt;
            if (_delay > 0f) return;
            dt = -_delay; // what is left of the frame
            Leave();
        }
        _elapsed += dt;

        var toTarget = _lastTargetPosition - GlobalPosition;
        var distance = toTarget.Length();
        var step = CombatMath.RocketSpeed * dt;
        if (distance <= ArriveDistance + step || _elapsed * 1000f > CombatMath.RocketLifetimeMs)
        {
            // Without its target it ends with a blast of its own (with one, the hit shows the damage).
            if (targetGone) _onFizzle?.Invoke(GlobalPosition);
            QueueFree();
            return;
        }
        (_position, _heading) = RocketFlight.Step(_position, _heading,
            new GameVector(_lastTargetPosition.X, _lastTargetPosition.Z), _elapsed, dt);
        _velocity = new Vector3(_heading.X, 0f, _heading.Y);
        GlobalPosition = new Vector3(_position.X, Height, _position.Y);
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
