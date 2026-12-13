using System;
using Godot;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// A laser bolt flying from the attacker to the target. It homes on the target node, so it always lands on the
/// ship even if it moves; the hit itself was already decided by the server. Purely visual.
/// </summary>
[GlobalClass]
public partial class LaserBolt : MeshInstance3D
{
    private const float Speed = 260f;
    private const float MinFlightSeconds = 0.1f; // visible for a few frames even point-blank
    private const float MaxFlightSeconds = 0.25f;
    private const float Height = 1f;

    private Vector3 _from;
    private Node3D? _target;
    private Vector3 _lastTargetPosition;
    private float _duration;
    private float _elapsed;
    private Action<Vector3>? _onArrive;

    /// <summary>
    /// Starts the bolt. <paramref name="onArrive"/> runs where it lands (e.g. damage text), also when the target was
    /// destroyed (and removed) on the way: then it lands where the target was last seen.
    /// </summary>
    public void Launch(Vector3 origin, Node3D target, Color color, Action<Vector3>? onArrive)
    {
        _from = origin with { Y = Height };
        _target = target;
        _lastTargetPosition = target.GlobalPosition with { Y = Height };
        _duration = Mathf.Clamp(_from.DistanceTo(_lastTargetPosition) / Speed, MinFlightSeconds, MaxFlightSeconds);
        _onArrive = onArrive;
        MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
        };
        UpdatePose(0f);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_target is not null && IsInstanceValid(_target))
            _lastTargetPosition = _target.GlobalPosition with { Y = Height };

        if (_elapsed >= _duration)
        {
            _onArrive?.Invoke(_lastTargetPosition);
            QueueFree();
            return;
        }
        UpdatePose(_elapsed / _duration);
    }

    private void UpdatePose(float t)
    {
        var position = _from.Lerp(_lastTargetPosition, t);
        GlobalPosition = position;
        var direction = _lastTargetPosition - _from;
        if (direction.LengthSquared() > 0.01f)
            LookAt(position + direction, Vector3.Up);
    }
}
