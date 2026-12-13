using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A player's drones around its ship (<see cref="ShipView"/>), bobbing a little each. The default formation has
/// three groups: a diamond of four places behind the ship and a "&lt;" / "&gt;" of three on each side (see
/// <see cref="Slots"/>). Each count takes the most symmetric places: behind first (1: the back one, 2: its sides,
/// 3: both, 4: the whole diamond), then the sides in pairs (one each: the outer places, two each: the inner ones,
/// three each: all). An odd count over 2 keeps three behind, an even one four. The formation is not fixed to the
/// hull: when the ship turns, it swings after it at a limited angular speed (<see cref="FollowDegreesPerSecond"/>),
/// so the drones fly towards their places. Only a look; what they carry counts on the server. Light
/// drones are cyan, heavy ones amber and larger.
/// </summary>
[GlobalClass]
public partial class DroneFormation : Node3D
{
    private const float Height = 1.1f;
    private const float BobHeight = 0.25f;
    /// <summary>Fastest the formation turns after the ship; it slows down over the last <see cref="EaseDegrees"/>.</summary>
    private const float FollowDegreesPerSecond = 300f;
    private const float EaseDegrees = 30f;

    // Places in grid units (x: to the right, y: forward from the ship's centre); a unit grows with the ship.
    private static readonly Vector2 RearFront = new(0f, -3.5f);
    private static readonly Vector2 RearLeft = new(-1f, -4.5f);
    private static readonly Vector2 RearRight = new(1f, -4.5f);
    private static readonly Vector2 RearBack = new(0f, -5.5f);
    private static readonly Vector2 SideFront = new(2f, 1.5f);
    private static readonly Vector2 SideOuter = new(3f, 0.5f);
    private static readonly Vector2 SideBack = new(2f, -0.5f);
    private static readonly Dictionary<int, Vector2[]> SlotCache = new();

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
        // A unit so that the side groups clear the hull.
        var unit = (radius + 1.5f) / 2f;
        var slots = Slots(count);
        for (var i = 0; i < count; i++)
        {
            var bob = Mathf.Sin((float)timeSeconds * 1.7f + _phase + i * 1.3f) * BobHeight;
            // The ship's nose is -Z, its right +X.
            _drones[i].Position = new Vector3(slots[i].X * unit, Height + bob, -slots[i].Y * unit);
            _drones[i].Rotation = new Vector3(0f, (float)timeSeconds * 1.2f + i, 0f);
        }
    }

    /// <summary>The places of <paramref name="count"/> drones, behind first, then the sides left and right in turn.</summary>
    public static Vector2[] Slots(int count)
    {
        if (SlotCache.TryGetValue(count, out var cached)) return cached;
        var rear = count <= 2 ? count : count % 2 == 0 ? 4 : 3;
        var slots = new List<Vector2>(count);
        slots.AddRange(rear switch
        {
            1 => [RearBack],
            2 => [RearLeft, RearRight],
            3 => [RearLeft, RearRight, RearBack],
            _ => [RearFront, RearLeft, RearRight, RearBack],
        });
        var perSide = Mathf.Min((count - rear) / 2, 3);
        Vector2[] side = perSide switch
        {
            0 => [],
            1 => [SideOuter],
            2 => [SideFront, SideBack],
            _ => [SideFront, SideOuter, SideBack],
        };
        foreach (var place in side)
        {
            slots.Add(place with { X = -place.X });
            slots.Add(place);
        }
        // More than ten (not sold today): the rest stack further back.
        for (var extra = 0; slots.Count < count; extra++) slots.Add(new Vector2(0f, -6.5f - extra));
        return SlotCache[count] = slots.ToArray();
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
