using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A player's drones around its ship (<see cref="ShipView"/>). They do not sway on their own: the whole formation
/// rises and sinks with the ship's idle bob (only that; the ship's rocking is not followed). The default formation has
/// three groups: a diamond of four places behind the ship and a "&lt;" / "&gt;" of three on each side (see
/// <see cref="Slots"/>). Each count takes the most symmetric places: behind first (1: the back one, 2: its sides,
/// 3: both, 4: the whole diamond), then the sides in pairs (one each: the outer places, two each: the inner ones,
/// three each: all). An odd count over 2 keeps three behind, an even one four. The three groups sit at the same
/// distance from the ship. A bought formation (<see cref="FormationCatalog"/>) puts the drones on its own places
/// instead. A layout made in the formation editor (<see cref="FormationLayouts"/>) replaces either for its drone
/// count (<see cref="Layout"/>). Each place is a fixed offset in the formation's frame,
/// so the drones move with the ship and keep their shape. When the ship turns, the whole formation turns after it as
/// one rigid piece, easing in and out (<see cref="FollowGain"/>, <see cref="TurnSharpness"/>, at most
/// <see cref="TurnSpeed"/>), never more than <see cref="MaxLag"/> behind (a quicker turn drags it along, so it never
/// turns back the other way); while it lags after a fast turn, the whole formation draws in towards the ship, the more
/// the faster the ship turned (<see cref="LagPull"/>, <see cref="FullPullTurnRate"/>), keeping its shape: no drone moves on its own, and
/// every drone points where the formation points (not where the ship points). The layouts are in metres for an 8 m
/// long, 6 m wide ship (the showroom's goliath_solace) and drawn <see cref="LayoutScale"/> times as wide, the same on
/// every ship: a bigger ship does not spread its formation. When the formation changes, the new one grows out of
/// the ship: from <see cref="GrowFrom"/> of its size to the whole in <see cref="GrowSeconds"/>, slowing down at the
/// end. Only a look; what they carry counts on the server.
/// Light drones are cyan darts; heavy ones (Sentinel) the amber Iris model (<see cref="SentinelModelPath"/>).
/// The drones are not nodes: <see cref="Draw"/> puts them in the <see cref="SpaceRenderer"/>'s batches every frame,
/// one batch (one draw call) per drone type for all ships.
/// </summary>
[GlobalClass]
public partial class DroneFormation : Node3D
{
    private const float Height = 1.1f;
    /// <summary>How fast (rad/s) the formation turns after the ship: half a turn in 0.5 s.</summary>
    private const float TurnSpeed = 2f * Mathf.Pi;
    /// <summary>
    /// The furthest (rad) the formation may lag behind the ship's heading; a quicker turn drags it along at this
    /// angle. Kept well under half a turn, so the shortest way round never flips and the formation never turns back.
    /// </summary>
    private const float MaxLag = Mathf.Pi / 2f;
    /// <summary>The turning speed wanted is this many times the angle still to go (rad/s per rad), up to <see cref="TurnSpeed"/>.</summary>
    private const float FollowGain = 4f;
    /// <summary>How quickly (1/s) the turning speed reaches the speed wanted: what eases the turn in and out.</summary>
    private const float TurnSharpness = 12f;
    /// <summary>
    /// How far out the whole formation sits (share of its distances) at the strongest pull: after the ship turned at
    /// <see cref="FullPullTurnRate"/> or faster, while the formation lags <see cref="FullPullLag"/> or more.
    /// </summary>
    private const float LagPull = 0.6f;
    /// <summary>The ship's turning speed (rad/s) that pulls the formation in fully; slower turns pull less, in proportion.</summary>
    private const float FullPullTurnRate = 12f;
    /// <summary>The lag (rad) from which the pull is full; a smaller lag pulls less, so the drones open up as they settle.</summary>
    private const float FullPullLag = Mathf.Pi / 6f;
    /// <summary>How quickly (1/s) the remembered strength of the last fast turn fades.</summary>
    private const float PullFade = 1.5f;
    /// <summary>How quickly (1/s) the formation's size follows the pull, so it never jumps.</summary>
    private const float PullSharpness = 8f;
    /// <summary>
    /// How much wider than its layout every formation is drawn: the size the Kale's formation had when formations
    /// still grew with the ship, now the same for every ship.
    /// </summary>
    public const float LayoutScale = 1.5f;
    /// <summary>A new formation starts at this share of its size...</summary>
    private const float GrowFrom = 0.15f;
    /// <summary>...and reaches its whole size in this long (s).</summary>
    private const float GrowSeconds = 0.6f;

    // Group centres (x: to the right, y: forward from the ship's centre).
    private static readonly Vector2 RearGroup = new(0f, -8.6f);
    private static readonly Vector2 RightGroup = new(8.6f, 0f);
    // Places within a group. The right group's "&gt;"; the left one mirrors it.
    private static readonly Vector2 RearFront = new(0f, 1.7f);
    private static readonly Vector2 RearLeft = new(-1.7f, 0f);
    private static readonly Vector2 RearRight = new(1.7f, 0f);
    private static readonly Vector2 RearBack = new(0f, -1.7f);
    private static readonly Vector2 SideFront = new(-0.7f, 1.7f);
    private static readonly Vector2 SideOuter = new(1.3f, 0f);
    private static readonly Vector2 SideBack = new(-0.7f, -1.7f);
    private static readonly Dictionary<int, (Vector2 Group, Vector2 Offset)[]> SlotCache = new();

    /// <summary>The Sentinel's model: nose to -Z, origin at the centre of its body, 4.96 m long as authored.</summary>
    private const string SentinelModelPath = "res://Assets/Drones/Iris/Iris.glb";
    /// <summary>Scales the Iris model to about 2.9 m long, the size the Sentinel has always had.</summary>
    private const float SentinelModelScale = 0.58f;
    private const float SparkScale = 1.55f;
    /// <summary>The Guardian has no model of its own yet: a larger violet Iris, about 3.5 m long.</summary>
    private const float GuardianModelScale = 0.7f;

    private static readonly Color SparkColor = new(0.35f, 0.9f, 1f);
    private static readonly Color SentinelColor = new(1f, 0.72f, 0.3f);
    private static readonly Color GuardianColor = new(0.72f, 0.5f, 1f);
    private static Mesh? _mesh;
    private static StandardMaterial3D? _sparkMaterial;
    private static StandardMaterial3D? _sentinelMaterial;
    private static StandardMaterial3D? _guardianMaterial;
    private static PackedScene? _sentinelModel;

    private readonly List<DroneType> _types = new();
    private FormationType _formation;
    /// <summary>Where the drones shown sit (<see cref="Layout"/>), and the layouts' version it was taken from.</summary>
    private Vector2[] _layout = [];
    private int _layoutVersion = -1;
    /// <summary>Each drone's place in the formation (scale included), set by <see cref="Place"/>.</summary>
    private Transform3D[] _places = [];
    /// <summary>Per drone type: its batches and where each sits in the drone.</summary>
    private (InstanceBatch Batch, Transform3D Local)[] _sparkParts = [];
    private (InstanceBatch Batch, Transform3D Local)[] _sentinelParts = [];
    private (InstanceBatch Batch, Transform3D Local)[] _guardianParts = [];
    private float _yaw;          // the formation's
    private float _yawSpeed;     // rad/s
    private float _shipYaw;      // the ship's, last frame
    private float _turnStrength; // 0..1: how fast the ship turned lately (FullPullTurnRate is 1), fading
    private float _pull = 1f;    // the formation's size now (share of its distances)
    private double _lastTime = -1;
    /// <summary>When the formation shown last changed (it grows from then), or -1: at its size.</summary>
    private double _grownFrom = -1;
    private bool _growNext;

    /// <summary>Shows these drones (as <see cref="DroneLook.Unpack"/> gives them), replacing the ones shown.</summary>
    public void SetDrones(IReadOnlyList<DroneType> drones, FormationType formation)
    {
        if (!FormationCatalog.IsKnown(formation)) formation = FormationType.Default;
        if (formation != _formation || drones.Count != _types.Count) _layoutVersion = -1; // taken again in Place
        // Another formation for drones already shown grows out of the ship (not the first look at them).
        if (formation != _formation && _types.Count > 0 && drones.Count > 0 && _lastTime >= 0) _growNext = true;
        _formation = formation;
        var same = drones.Count == _types.Count;
        for (var i = 0; same && i < drones.Count; i++) same = drones[i] == _types[i];
        if (same) return;
        _types.Clear();
        _types.AddRange(drones);
        _places = new Transform3D[drones.Count];
        if (SpaceRenderer.Current is not { } renderer) return;
        if (_sparkParts.Length == 0) _sparkParts = SparkParts(renderer);
        if (_sentinelParts.Length == 0) _sentinelParts = IrisParts(renderer, _sentinelMaterial ??= IrisMaterial(SentinelColor));
        if (_guardianParts.Length == 0) _guardianParts = IrisParts(renderer, _guardianMaterial ??= IrisMaterial(GuardianColor));
    }

    /// <summary>Puts this frame's drones in their batches (after <see cref="Place"/>).</summary>
    public void Draw()
    {
        if (_types.Count == 0) return;
        var formation = GlobalTransform;
        for (var i = 0; i < _types.Count; i++)
        {
            var drone = formation * _places[i];
            var parts = _types[i] switch
            {
                DroneType.Sentinel => _sentinelParts,
                DroneType.Guardian => _guardianParts,
                _ => _sparkParts,
            };
            if (parts.Length == 1 && parts[0].Local == Transform3D.Identity)
            {
                parts[0].Batch.Add(drone); // a one-mesh drone: no extra product
                continue;
            }
            foreach (var (batch, local) in parts) batch.Add(drone * local);
        }
    }

    /// <summary>
    /// Places the drones for this frame: <paramref name="yaw"/> is the ship's and
    /// <paramref name="bob"/> how far (m) its model is raised by its idle bob, which the whole formation follows.
    /// </summary>
    public void Place(float yaw, double timeSeconds, float bob)
    {
        var dt = _lastTime < 0 ? 0f : (float)Mathf.Clamp(timeSeconds - _lastTime, 0, 0.25);
        if (_lastTime < 0) // first frame: start in place
        {
            _yaw = _shipYaw = yaw;
            _yawSpeed = _turnStrength = 0f;
            _pull = 1f;
        }
        _lastTime = timeSeconds;
        // The whole formation turns towards the ship's heading the shortest way round, easing in and out: the speed it
        // wants grows with the angle still to go (up to TurnSpeed) and its speed follows that smoothly. It never lags
        // more than MaxLag behind: past that it is dragged along with the ship.
        var left = Mathf.AngleDifference(_yaw, yaw);
        if (Mathf.Abs(left) > MaxLag)
        {
            _yaw = Mathf.Wrap(yaw - Mathf.Sign(left) * MaxLag, -Mathf.Pi, Mathf.Pi);
            left = Mathf.Sign(left) * MaxLag;
        }
        var wanted = Mathf.Clamp(left * FollowGain, -TurnSpeed, TurnSpeed);
        _yawSpeed = Mathf.Lerp(_yawSpeed, wanted, 1f - Mathf.Exp(-TurnSharpness * dt));
        var turn = _yawSpeed * dt;
        if (Mathf.Abs(turn) > Mathf.Abs(left) && Mathf.Sign(turn) == Mathf.Sign(left)) // there: stop, do not pass it
        {
            turn = left;
            _yawSpeed = 0f;
        }
        _yaw = Mathf.Wrap(_yaw + turn, -Mathf.Pi, Mathf.Pi);
        // While it lags after a fast turn, the whole formation draws in towards the ship, keeping its shape: the faster
        // the ship turned, the more. A slow or small turn hardly pulls it in.
        if (dt > 0f)
        {
            var shipRate = Mathf.Abs(Mathf.AngleDifference(_shipYaw, yaw)) / dt;
            _turnStrength = Mathf.Max(_turnStrength * Mathf.Exp(-PullFade * dt), Mathf.Min(shipRate / FullPullTurnRate, 1f));
        }
        _shipYaw = yaw;
        var lag = Mathf.Clamp(Mathf.Abs(Mathf.AngleDifference(_yaw, yaw)) / FullPullLag, 0f, 1f);
        var pullWanted = Mathf.Lerp(1f, LagPull, _turnStrength * lag);
        _pull = Mathf.Lerp(_pull, pullWanted, 1f - Mathf.Exp(-PullSharpness * dt));
        var pull = _pull;
        Rotation = new Vector3(0f, _yaw, 0f);
        Position = new Vector3(0f, bob, 0f);

        var count = _types.Count;
        if (count == 0) return;
        if (_layoutVersion != FormationLayouts.Version || _layout.Length != count)
        {
            _layout = Layout(_formation, count);
            _layoutVersion = FormationLayouts.Version;
        }
        if (_growNext)
        {
            _growNext = false;
            _grownFrom = timeSeconds;
        }
        var grow = 1f;
        if (_grownFrom >= 0)
        {
            var t = Mathf.Clamp((float)(timeSeconds - _grownFrom) / GrowSeconds, 0f, 1f);
            grow = Mathf.Lerp(GrowFrom, 1f, 1f - Mathf.Pow(1f - t, 3f)); // eases out
            if (t >= 1f) _grownFrom = -1;
        }
        var size = LayoutScale * pull * grow;
        for (var i = 0; i < count; i++)
        {
            var place = _layout[i] * size;
            // The formation's forward is -Z, its right +X; the drone mesh points -Z too, as the formation does.
            var scale = _types[i] switch
            {
                DroneType.Sentinel => SentinelModelScale,
                DroneType.Guardian => GuardianModelScale,
                _ => SparkScale,
            };
            _places[i] = new Transform3D(Basis.Identity.Scaled(Vector3.One * scale),
                new Vector3(place.X, Height, -place.Y));
        }
    }

    /// <summary>
    /// Where <paramref name="count"/> drones sit in <paramref name="formation"/>, in metres
    /// (X to the right, Y forward): the hand-made layout if there is one, else the built-in places.
    /// </summary>
    public static Vector2[] Layout(FormationType formation, int count)
    {
        if (count <= 0) return [];
        if (FormationLayouts.Get(formation, count) is { } made) return made;
        if (formation == FormationType.Default)
            return System.Array.ConvertAll(Slots(count), slot => slot.Group + slot.Offset);
        return System.Array.ConvertAll(FormationCatalog.Places(formation, count), p => new Vector2(p.X, p.Y));
    }

    /// <summary>
    /// The places of <paramref name="count"/> drones, behind first, then the sides left and right in turn: each a
    /// group centre and a place within the group, in metres.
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

    /// <summary>The Iris model comes without materials; its thin fins are seen from both sides.</summary>
    private static StandardMaterial3D IrisMaterial(Color color) => Material(color, BaseMaterial3D.CullModeEnum.Disabled);

    /// <summary>The Sentinel (amber) and the Guardian (violet, larger): the Iris model.</summary>
    private static (InstanceBatch, Transform3D)[] IrisParts(SpaceRenderer renderer, StandardMaterial3D material)
    {
        _sentinelModel ??= GD.Load<PackedScene>(SentinelModelPath);
        var parts = ModelParts.Of(_sentinelModel);
        var result = new (InstanceBatch, Transform3D)[parts.Length];
        for (var i = 0; i < parts.Length; i++) result[i] = (renderer.Batch(parts[i].Mesh, material), parts[i].Local);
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
