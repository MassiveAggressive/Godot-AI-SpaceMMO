using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A player's drones around its ship (<see cref="ShipView"/>), bobbing a little each. The default formation has
/// three groups: a diamond of four places behind the ship and a "&lt;" / "&gt;" of three on each side (see
/// <see cref="Slots"/>). Each count takes the most symmetric places: behind first (1: the back one, 2: its sides,
/// 3: both, 4: the whole diamond), then the sides in pairs (one each: the outer places, two each: the inner ones,
/// three each: all). An odd count over 2 keeps three behind, an even one four. Each place is a fixed offset from
/// the ship's centre in the ship's own frame, so the formation moves with the ship and keeps its shape. When the
/// ship turns, the places turn about its centre by the same angle, but the drones do not jump there: the formation
/// swings after the ship on a critically damped spring (<see cref="FollowFrequency"/>), easing in and out, all
/// drones together so the shape holds. The further the formation is turned from its places, the closer its groups
/// draw to the ship (<see cref="TurnedAroundPull"/> at 180°, linearly), each group keeping its own shape, so the
/// drones swing round in a tighter circle and spread out again as they settle. Each drone turns its nose to where the ship
/// points on a quick spring of its own (<see cref="NoseFrequency"/>), so it keeps the ship's heading closely but
/// eases into each turn instead of snapping. Distances are in metres for a ship of
/// <see cref="ReferenceRadius"/> and grow with bigger ships. A bought formation (<see cref="FormationCatalog"/>) puts
/// the drones on its own places instead; while turning, each draws in towards the ship but stays at least
/// <see cref="MinPulledDistance"/> from it. Only a look; what they carry counts on the server.
/// Light drones are cyan darts; heavy ones (Sentinel) the amber Iris model (<see cref="SentinelModelPath"/>).
/// The drones are not nodes: <see cref="Draw"/> puts them in the <see cref="SpaceRenderer"/>'s batches every frame,
/// one batch (one draw call) per drone type for all ships.
/// </summary>
[GlobalClass]
public partial class DroneFormation : Node3D
{
    private const float Height = 1.1f;
    private const float BobHeight = 0.25f;
    /// <summary>Stiffness (rad/s) of the spring that swings the formation after the ship; it settles in about 4 / this s.</summary>
    private const float FollowFrequency = 8f;
    /// <summary>
    /// Stiffness (rad/s) of the spring that turns each drone's nose to the ship's heading: well ahead of the
    /// formation's swing, so the noses stay close to the ship's heading, but soft enough not to snap.
    /// </summary>
    private const float NoseFrequency = 16f;
    /// <summary>
    /// How far out the groups sit (share of their distance) while the formation lags the ship by 180°; at smaller
    /// angles it scales linearly up to 1 when the formation is in place.
    /// </summary>
    private const float TurnedAroundPull = 0.5f;
    /// <summary>
    /// The ship radius (<see cref="ShipView.Radius"/>) the distances below are measured for (an 8 m long, 6 m wide
    /// ship such as the showroom's goliath_solace).
    /// </summary>
    private const float ReferenceRadius = 4.5f;
    /// <summary>The closest a bought formation's drone draws in to the ship while the formation swings round.</summary>
    private const float MinPulledDistance = 5.5f;

    // Group centres (x: to the right, y: forward from the ship's centre).
    private static readonly Vector2 RearGroup = new(0f, -8.4f);
    private static readonly Vector2 RightGroup = new(8.6f, 0f);
    // Places within a group. The right group's "&gt;"; the left one mirrors it.
    private static readonly Vector2 RearFront = new(0f, 1.6f);
    private static readonly Vector2 RearLeft = new(-1.9f, 0f);
    private static readonly Vector2 RearRight = new(1.9f, 0f);
    private static readonly Vector2 RearBack = new(0f, -1.6f);
    private static readonly Vector2 SideFront = new(-0.7f, 1.7f);
    private static readonly Vector2 SideOuter = new(1.3f, 0f);
    private static readonly Vector2 SideBack = new(-0.7f, -1.7f);
    private static readonly Dictionary<int, (Vector2 Group, Vector2 Offset)[]> SlotCache = new();

    /// <summary>The Sentinel's model: nose to -Z, origin at the centre of its body, 4.96 m long as authored.</summary>
    private const string SentinelModelPath = "res://Assets/Drones/Iris/Iris.glb";
    /// <summary>Scales the Iris model to about 2.9 m long, the size the Sentinel has always had.</summary>
    private const float SentinelModelScale = 0.58f;
    private const float SparkScale = 1.55f;

    private static readonly Color SparkColor = new(0.35f, 0.9f, 1f);
    private static readonly Color SentinelColor = new(1f, 0.72f, 0.3f);
    private static Mesh? _mesh;
    private static StandardMaterial3D? _sparkMaterial;
    private static StandardMaterial3D? _sentinelMaterial;
    private static PackedScene? _sentinelModel;

    private readonly List<DroneType> _types = new();
    private FormationType _formation;
    /// <summary>The bought formation's places for the drones shown (empty for the default one).</summary>
    private Vector2[] _custom = [];
    /// <summary>Each drone's place in the formation (scale included), set by <see cref="Place"/>.</summary>
    private Transform3D[] _places = [];
    /// <summary>Per drone type: its batches and where each sits in the drone.</summary>
    private (InstanceBatch Batch, Transform3D Local)[] _sparkParts = [];
    private (InstanceBatch Batch, Transform3D Local)[] _sentinelParts = [];
    private float _phase;
    private float _yaw;          // the formation's
    private float _yawSpeed;     // rad/s
    private float _noseYaw;      // where the drones point
    private float _noseYawSpeed;
    private double _lastTime = -1;

    /// <summary>Shows these drones (as <see cref="DroneLook.Unpack"/> gives them), replacing the ones shown.</summary>
    public void SetDrones(IReadOnlyList<DroneType> drones, FormationType formation, float phase)
    {
        _phase = phase;
        if (!FormationCatalog.IsKnown(formation)) formation = FormationType.Default;
        if (formation != _formation || drones.Count != _types.Count)
        {
            _formation = formation;
            _custom = formation == FormationType.Default ? []
                : System.Array.ConvertAll(FormationCatalog.Places(formation, drones.Count), p => new Vector2(p.X, p.Y));
        }
        var same = drones.Count == _types.Count;
        for (var i = 0; same && i < drones.Count; i++) same = drones[i] == _types[i];
        if (same) return;
        _types.Clear();
        _types.AddRange(drones);
        _places = new Transform3D[drones.Count];
        if (SpaceRenderer.Current is not { } renderer) return;
        if (_sparkParts.Length == 0) _sparkParts = SparkParts(renderer);
        if (_sentinelParts.Length == 0) _sentinelParts = SentinelParts(renderer);
    }

    /// <summary>Puts this frame's drones in their batches (after <see cref="Place"/>).</summary>
    public void Draw()
    {
        if (_types.Count == 0) return;
        var formation = GlobalTransform;
        for (var i = 0; i < _types.Count; i++)
        {
            var drone = formation * _places[i];
            var parts = _types[i] == DroneType.Sentinel ? _sentinelParts : _sparkParts;
            if (parts.Length == 1 && parts[0].Local == Transform3D.Identity)
            {
                parts[0].Batch.Add(drone); // a one-mesh drone: no extra product
                continue;
            }
            foreach (var (batch, local) in parts) batch.Add(drone * local);
        }
    }

    /// <summary>Places the drones for this frame: <paramref name="yaw"/> is the ship's, <paramref name="radius"/> its size.</summary>
    public void Place(float yaw, float radius, double timeSeconds)
    {
        var dt = _lastTime < 0 ? 0f : (float)Mathf.Clamp(timeSeconds - _lastTime, 0, 0.25);
        if (_lastTime < 0) _yaw = _noseYaw = yaw; // first frame: start in place
        _lastTime = timeSeconds;
        Spring(ref _yaw, ref _yawSpeed, yaw, FollowFrequency, dt);
        Spring(ref _noseYaw, ref _noseYawSpeed, yaw, NoseFrequency, dt);
        Rotation = new Vector3(0f, _yaw, 0f);

        var count = _types.Count;
        if (count == 0) return;
        var slots = _custom.Length == count ? null : Slots(count);
        // The formation is turned by _yaw; this turns each drone the rest of the way to where its nose points.
        var heading = Mathf.AngleDifference(_yaw, _noseYaw);
        var size = radius / ReferenceRadius;
        // The further the formation still has to turn, the closer the groups draw in.
        var behind = Mathf.Abs(Mathf.AngleDifference(_yaw, yaw)) / Mathf.Pi;
        var pull = Mathf.Lerp(1f, TurnedAroundPull, behind);
        for (var i = 0; i < count; i++)
        {
            Vector2 place;
            if (slots is null)
            {
                // A bought formation: each place draws in on its own, never closer than MinPulledDistance.
                var far = _custom[i];
                var length = far.Length();
                var pulled = Mathf.Max(length * pull, Mathf.Min(length, MinPulledDistance));
                place = far * (pulled / length) * size;
            }
            else
            {
                var (group, offset) = slots[i];
                place = (group * pull + offset) * size;
            }
            var bob = Mathf.Sin((float)timeSeconds * 1.7f + _phase + i * 1.3f) * BobHeight;
            // The ship's nose is -Z, its right +X; the drone mesh points -Z too.
            var scale = _types[i] == DroneType.Sentinel ? SentinelModelScale : SparkScale;
            _places[i] = new Transform3D(new Basis(Vector3.Up, heading).Scaled(Vector3.One * scale),
                new Vector3(place.X, Height + bob, -place.Y));
        }
    }

    /// <summary>
    /// Moves <paramref name="angle"/> towards <paramref name="goal"/> on a critically damped spring of
    /// <paramref name="omega"/> rad/s (no overshoot), solved exactly over <paramref name="dt"/> so any frame time is stable.
    /// </summary>
    private static void Spring(ref float angle, ref float speed, float goal, float omega, float dt)
    {
        var error = Mathf.AngleDifference(goal, angle); // shortest way round
        var decay = Mathf.Exp(-omega * dt);
        var push = speed + omega * error;
        error = (error + push * dt) * decay;
        speed = (speed - omega * push * dt) * decay;
        angle = Mathf.Wrap(goal + error, -Mathf.Pi, Mathf.Pi);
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

    /// <summary>The Spark: a cyan dart about 2.3 m long.</summary>
    private static (InstanceBatch, Transform3D)[] SparkParts(SpaceRenderer renderer) =>
        [(renderer.Batch(Mesh(), _sparkMaterial ??= Material(SparkColor)), Transform3D.Identity)];

    /// <summary>The Sentinel: the amber Iris model. It comes without materials; its thin fins are seen from both sides.</summary>
    private static (InstanceBatch, Transform3D)[] SentinelParts(SpaceRenderer renderer)
    {
        _sentinelModel ??= GD.Load<PackedScene>(SentinelModelPath);
        _sentinelMaterial ??= Material(SentinelColor, BaseMaterial3D.CullModeEnum.Disabled);
        var parts = ModelParts.Of(_sentinelModel);
        var result = new (InstanceBatch, Transform3D)[parts.Length];
        for (var i = 0; i < parts.Length; i++) result[i] = (renderer.Batch(parts[i].Mesh, _sentinelMaterial), parts[i].Local);
        return result;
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

    private static StandardMaterial3D Material(Color color, BaseMaterial3D.CullModeEnum cull = BaseMaterial3D.CullModeEnum.Back) => new()
    {
        CullMode = cull,
        AlbedoColor = color,
        Metallic = 0.5f,
        Roughness = 0.35f,
        EmissionEnabled = true,
        Emission = color,
        EmissionEnergyMultiplier = 0.9f,
    };
}
