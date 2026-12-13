using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A player's drones around its ship (<see cref="ShipView"/>): small glowing craft in an arc behind and beside the
/// hull, bobbing a little each. The formation is not fixed to the hull: when the ship turns, it swings after it at a
/// limited angular speed (<see cref="FollowDegreesPerSecond"/>), so the drones fly towards their places. Only a look; what they carry counts on the server. Light
/// drones are cyan, heavy ones amber and larger.
/// </summary>
[GlobalClass]
public partial class DroneFormation : Node3D
{
    /// <summary>Widest gap between neighbours, and the widest the whole arc gets.</summary>
    private const float MaxStepDegrees = 30f;
    private const float MaxArcDegrees = 230f;
    private const float Height = 1.1f;
    private const float BobHeight = 0.25f;
    /// <summary>Fastest the formation turns after the ship; it slows down over the last <see cref="EaseDegrees"/>.</summary>
    private const float FollowDegreesPerSecond = 110f;
    private const float EaseDegrees = 25f;

    private static readonly Color SparkColor = new(0.35f, 0.9f, 1f);
    private static readonly Color SentinelColor = new(1f, 0.72f, 0.3f);
    private static Mesh? _mesh;
    private static StandardMaterial3D? _sparkMaterial;
    private static StandardMaterial3D? _sentinelMaterial;

    private readonly List<MeshInstance3D> _drones = new();
    private float _phase;
    private float _yaw;
    private double _lastTime = -1;

    /// <summary>Shows these drones (as <see cref="DroneLook.Unpack"/> gives them), replacing the ones shown.</summary>
    public void SetDrones(IReadOnlyList<DroneType> drones, float phase)
    {
        _phase = phase;
        if (drones.Count == _drones.Count)
        {
            for (var i = 0; i < drones.Count; i++) Style(_drones[i], drones[i]);
            return;
        }
        foreach (var drone in _drones) drone.QueueFree();
        _drones.Clear();
        foreach (var type in drones)
        {
            var drone = new MeshInstance3D { Mesh = Mesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            Style(drone, type);
            AddChild(drone);
            _drones.Add(drone);
        }
    }

    /// <summary>Places the drones for this frame: <paramref name="yaw"/> is the ship's, <paramref name="radius"/> its size.</summary>
    public void Place(float yaw, float radius, double timeSeconds)
    {
        var dt = _lastTime < 0 ? 0f : (float)Mathf.Clamp(timeSeconds - _lastTime, 0, 0.25);
        if (_lastTime < 0) _yaw = yaw; // first frame: start in place
        _lastTime = timeSeconds;
        var remaining = Mathf.AngleDifference(_yaw, yaw);
        var maxRate = Mathf.DegToRad(FollowDegreesPerSecond);
        var rate = Mathf.Min(maxRate, Mathf.Abs(remaining) / Mathf.DegToRad(EaseDegrees) * maxRate);
        var turn = Mathf.Sign(remaining) * Mathf.Min(Mathf.Abs(remaining), rate * dt);
        _yaw = Mathf.Wrap(_yaw + turn, -Mathf.Pi, Mathf.Pi);
        Rotation = new Vector3(0f, _yaw, 0f);
        var count = _drones.Count;
        if (count == 0) return;
        var distance = radius * 1.1f + 2.5f;
        var step = Mathf.DegToRad(Mathf.Min(MaxStepDegrees, MaxArcDegrees / count));
        for (var i = 0; i < count; i++)
        {
            // 0 is straight ahead (-Z); the arc is centred behind the ship (pi).
            var angle = Mathf.Pi + (i - (count - 1) / 2f) * step;
            var bob = Mathf.Sin((float)timeSeconds * 1.7f + _phase + i * 1.3f) * BobHeight;
            _drones[i].Position = new Vector3(Mathf.Sin(angle) * distance, Height + bob, -Mathf.Cos(angle) * distance);
            _drones[i].Rotation = new Vector3(0f, (float)timeSeconds * 1.2f + i, 0f);
        }
    }

    private static void Style(MeshInstance3D drone, DroneType type)
    {
        var heavy = type == DroneType.Sentinel;
        drone.MaterialOverride = heavy ? _sentinelMaterial ??= Material(SentinelColor) : _sparkMaterial ??= Material(SparkColor);
        drone.Scale = Vector3.One * (heavy ? 1.3f : 1f);
    }

    /// <summary>A small double pyramid, about 0.9 m across.</summary>
    private static Mesh Mesh()
    {
        if (_mesh is not null) return _mesh;
        var sphere = new SphereMesh { Radius = 0.45f, Height = 0.6f, RadialSegments = 4, Rings = 1 };
        _mesh = sphere;
        return _mesh;
    }

    private static StandardMaterial3D Material(Color color) => new()
    {
        AlbedoColor = color,
        Metallic = 0.5f,
        Roughness = 0.35f,
        EmissionEnabled = true,
        Emission = color,
        EmissionEnergyMultiplier = 0.9f,
    };
}
