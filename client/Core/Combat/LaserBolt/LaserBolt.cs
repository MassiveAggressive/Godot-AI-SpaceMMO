using System;
using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// A laser bolt flying from the attacker to the target. It homes on the target node, so it always lands on the
/// ship even if it moves; the hit itself was already decided by the server. Purely visual. Drawn in one batch with
/// all other bolts (<see cref="SpaceRenderer"/>), colored per bolt. Ships whose model shows its weapons fire a slimmer
/// bolt from each muzzle (<see cref="LaunchFromMuzzle"/>); the others one from their middle.
/// </summary>
[GlobalClass]
public partial class LaserBolt : Node3D
{
    private static readonly BoxMesh BoltMesh = new() { Size = new Vector3(0.35f, 0.35f, Length) };
    private static readonly StandardMaterial3D BoltMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        VertexColorUseAsAlbedo = true, // the bolt's color, per instance
        VertexColorIsSrgb = true,
    };

    private const float Length = 4f;
    /// <summary>Width of a muzzle's bolt against the ship's single one: many fly side by side, out of a thin barrel.</summary>
    private const float MuzzleBoltWidth = 0.5f;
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
    private Color _color = Colors.White;
    private InstanceBatch? _batch;
    private float _width = 1f;
    /// <summary>The ship and weapon it leaves from, until its first frame has shown it at the muzzle.</summary>
    private ShipView? _attacker;
    private int _muzzle;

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
        _color = color;
        _batch = SpaceRenderer.Current?.Batch(BoltMesh, BoltMaterial);
        UpdatePose(0f);
    }

    /// <summary>As <see cref="Launch"/>, from the muzzle of one of the attacker's weapons.</summary>
    public void LaunchFromMuzzle(ShipView attacker, int muzzle, Node3D target, Color color, Action<Vector3>? onArrive)
    {
        Launch(attacker.GlobalPosition, target, color, onArrive);
        _attacker = attacker;
        _muzzle = muzzle;
        _width = MuzzleBoltWidth;
        _from = attacker.MuzzlePosition(muzzle);
        UpdatePose(0f);
    }

    /// <summary>Its first frame: the back end at the muzzle, where the ship has moved and turned it by now.</summary>
    private void LeaveMuzzle()
    {
        if (IsInstanceValid(_attacker)) _from = _attacker!.MuzzlePosition(_muzzle);
        _attacker = null;
        var way = _lastTargetPosition - _from;
        _from += way.LimitLength(Length) / 2f;
        _duration = Mathf.Clamp(way.Length() / Speed, MinFlightSeconds, MaxFlightSeconds);
    }

    public override void _Process(double delta)
    {
        if (_attacker is null) _elapsed += (float)delta;
        if (_target is not null && IsInstanceValid(_target))
            _lastTargetPosition = _target.GlobalPosition with { Y = Height };
        if (_attacker is not null) LeaveMuzzle();

        if (_elapsed >= _duration)
        {
            _onArrive?.Invoke(_lastTargetPosition);
            QueueFree();
            return;
        }
        UpdatePose(_elapsed / _duration);
        _batch?.Add(GlobalTransform.ScaledLocal(new Vector3(_width, _width, 1f)), _color);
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
