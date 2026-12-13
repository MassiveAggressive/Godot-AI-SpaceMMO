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
/// keeping its size. The drones do not sit on their places either: each flies after its own on a critically damped
/// spring (<see cref="FollowFrequency"/>), so they trail the ship when it moves and swing round when it turns.
/// Each drone points its nose the way the ship points. Distances are in metres for a ship of
/// <see cref="ReferenceRadius"/> and grow with bigger ships. Only a look; what they carry counts on the server.
/// Light drones are cyan, heavy ones amber and larger.
/// </summary>
[GlobalClass]
public partial class DroneFormation : Node3D
{
    private const float Height = 1.1f;
    private const float BobHeight = 0.25f;
    /// <summary>Fastest the formation turns after the ship; it slows down over the last <see cref="EaseDegrees"/>.</summary>
    private const float FollowDegreesPerSecond = 300f;
    private const float EaseDegrees = 30f;
    /// <summary>How fast each drone turns its nose after the ship's.</summary>
    private const float DroneTurnDegreesPerSecond = 720f;
    /// <summary>Stiffness of the spring that pulls a drone to its place (rad/s): at speed v it trails 2v / this.</summary>
    private const float FollowFrequency = 10f;
    /// <summary>Further than this from its place (a jump, a snap), a drone is put there straight away.</summary>
    private const float SnapDistance = 60f;

    /// <summary>The ship radius (<see cref="ShipView.Radius"/>) the distances below are measured for.</summary>
    private const float ReferenceRadius = 4.5f;

    // Group centres (x: to the right, y: forward from the ship's centre).
    private static readonly Vector2 RearGroup = new(0f, -11f);
    private static readonly Vector2 RightGroup = new(9.5f, 0f);
    // Places within a group. The right group's "&gt;"; the left one mirrors it.
    private static readonly Vector2 RearFront = new(0f, 1.8f);
    private static readonly Vector2 RearLeft = new(-2.3f, 0f);
    private static readonly Vector2 RearRight = new(2.3f, 0f);
    private static readonly Vector2 RearBack = new(0f, -1.8f);
    private static readonly Vector2 SideFront = new(-0.8f, 1.9f);
    private static readonly Vector2 SideOuter = new(1.5f, 0f);
    private static readonly Vector2 SideBack = new(-0.8f, -1.9f);
    private static readonly Dictionary<int, (Vector2 Group, Vector2 Offset)[]> SlotCache = new();

    private static readonly Color SparkColor = new(0.35f, 0.9f, 1f);
    private static readonly Color SentinelColor = new(1f, 0.72f, 0.3f);
    private static Mesh? _mesh;
    private static StandardMaterial3D? _sparkMaterial;
    private static StandardMaterial3D? _sentinelMaterial;

    private readonly List<MeshInstance3D> _drones = new();
    private readonly List<Vector3> _velocities = new(); // m/s, world
    private bool _placed;                               // the drones stand somewhere already
    private float _phase;
    private float _yaw;          // the formation's
    private float _droneYaw;     // where the drones point their noses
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
        _velocities.Clear();
        _placed = false;
        foreach (var type in drones)
        {
            // Placed in world space, so that they trail the ship instead of moving with it.
            var drone = new MeshInstance3D { Mesh = Mesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, TopLevel = true };
            Style(drone, type);
            AddChild(drone);
            _drones.Add(drone);
            _velocities.Add(Vector3.Zero);
        }
    }

    /// <summary>Places the drones for this frame: <paramref name="yaw"/> is the ship's, <paramref name="radius"/> its size.</summary>
    public void Place(float yaw, float radius, double timeSeconds)
    {
        var dt = _lastTime < 0 ? 0f : (float)Mathf.Clamp(timeSeconds - _lastTime, 0, 0.25);
        if (_lastTime < 0) _yaw = _droneYaw = yaw; // first frame: start in place
        _lastTime = timeSeconds;
        Follow(ref _yaw, yaw, FollowDegreesPerSecond, dt);
        Follow(ref _droneYaw, yaw, DroneTurnDegreesPerSecond, dt);
        Rotation = new Vector3(0f, _yaw, 0f);

        var count = _drones.Count;
        if (count == 0) return;
        var slots = Slots(count);
        var size = radius / ReferenceRadius;
        var frame = GlobalTransform;
        // Critically damped spring, integrated exactly over the frame (stable at any frame time).
        var decay = Mathf.Exp(-FollowFrequency * dt);
        for (var i = 0; i < count; i++)
        {
            var (group, offset) = slots[i];
            var place = (group + offset) * size;
            var bob = Mathf.Sin((float)timeSeconds * 1.7f + _phase + i * 1.3f) * BobHeight;
            // The ship's nose is -Z, its right +X; the drone mesh points -Z too.
            var target = frame * new Vector3(place.X, Height + bob, -place.Y);
            var drone = _drones[i];
            var error = drone.GlobalPosition - target;
            if (!_placed || error.Length() > SnapDistance)
            {
                drone.GlobalPosition = target;
                _velocities[i] = Vector3.Zero;
            }
            else
            {
                var velocity = _velocities[i];
                var push = velocity + FollowFrequency * error;
                drone.GlobalPosition = target + (error + push * dt) * decay;
                _velocities[i] = (velocity - FollowFrequency * push * dt) * decay;
            }
            drone.GlobalRotation = new Vector3(0f, _droneYaw, 0f);
        }
        _placed = true;
    }

    /// <summary>Turns <paramref name="angle"/> towards <paramref name="goal"/>, easing in at the end.</summary>
    private static void Follow(ref float angle, float goal, float degreesPerSecond, float dt)
    {
        var remaining = Mathf.AngleDifference(angle, goal);
        var maxRate = Mathf.DegToRad(degreesPerSecond);
        var rate = Mathf.Min(maxRate, Mathf.Abs(remaining) / Mathf.DegToRad(EaseDegrees) * maxRate);
        var turn = Mathf.Sign(remaining) * Mathf.Min(Mathf.Abs(remaining), rate * dt);
        angle = Mathf.Wrap(angle + turn, -Mathf.Pi, Mathf.Pi);
    }

    /// <summary>
    /// The places of <paramref name="count"/> drones, behind first, then the sides left and right in turn: each a
    /// group centre and a place within the group, in metres for a ship of <see cref="ReferenceRadius"/>.
    /// </summary>
    public static (Vector2 Group, Vector2 Offset)[] Slots(int count)
    {
        if (SlotCache.TryGetValue(count, out var cached)) return cached;
        var rear = count <= 2 ? count : count % 2 == 0 ? 4 : 3;
        var slots = new List<(Vector2, Vector2)>(count);
        Vector2[] rearPlaces = rear switch
        {
            1 => [RearBack],
            2 => [RearLeft, RearRight],
            3 => [RearLeft, RearRight, RearBack],
            _ => [RearFront, RearLeft, RearRight, RearBack],
        };
        foreach (var place in rearPlaces) slots.Add((RearGroup, place));
        var perSide = Mathf.Min((count - rear) / 2, 3);
        Vector2[] side = perSide switch
        {
            0 => [],
            1 => [SideOuter],
            2 => [SideFront, SideBack],
            _ => [SideFront, SideOuter, SideBack],
        };
        var leftGroup = RightGroup with { X = -RightGroup.X };
        foreach (var place in side)
        {
            slots.Add((leftGroup, place with { X = -place.X }));
            slots.Add((RightGroup, place));
        }
        // More than ten (not sold today): the rest stack further back.
        for (var extra = 0; slots.Count < count; extra++) slots.Add((RearGroup, new Vector2(0f, -3.6f - 1.8f * extra)));
        return SlotCache[count] = slots.ToArray();
    }

    private static void Style(MeshInstance3D drone, DroneType type)
    {
        var heavy = type == DroneType.Sentinel;
        drone.MaterialOverride = heavy ? _sentinelMaterial ??= Material(SentinelColor) : _sparkMaterial ??= Material(SparkColor);
        drone.Scale = Vector3.One * (heavy ? 1.9f : 1.55f); // about 2.3 m and 2.9 m long
    }

    /// <summary>A slim flat dart with its nose to -Z and a notched tail, 1.5 m long and 0.85 m across.</summary>
    private static Mesh Mesh()
    {
        if (_mesh is not null) return _mesh;
        var nose = new Vector3(0f, 0f, -1f);
        var left = new Vector3(-0.42f, 0f, 0.5f);
        var right = new Vector3(0.42f, 0f, 0.5f);
        var tail = new Vector3(0f, 0f, 0.1f);
        var top = new Vector3(0f, 0.2f, -0.05f);
        var bottom = new Vector3(0f, -0.14f, -0.05f);
        var st = new SurfaceTool();
        st.Begin(Godot.Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue); // flat faces
        // Clockwise seen from outside (Godot's front faces).
        Vector3[] triangles =
        [
            nose, top, left, nose, right, top, left, top, tail, right, tail, top,
            nose, left, bottom, nose, bottom, right, left, tail, bottom, right, bottom, tail,
        ];
        foreach (var vertex in triangles) st.AddVertex(vertex);
        st.GenerateNormals();
        _mesh = st.Commit();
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
