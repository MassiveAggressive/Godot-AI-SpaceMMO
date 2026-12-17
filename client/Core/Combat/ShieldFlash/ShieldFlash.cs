using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// A hit on a shield: a short piece of the shield ring round the ship lights up on the side the shot came from, as if
/// the ring there took the hit, and fades. The piece is a flat band on the ship's plane, brightest in its middle and
/// fading towards its ends and edges; it stays on that side of the ship while it moves. Purely visual; drawn in one
/// batch with all other flashes (<see cref="SpaceRenderer"/>), fading per instance.
/// </summary>
[GlobalClass]
public partial class ShieldFlash : Node3D
{
    private const float LifetimeSeconds = 0.4f;
    private const float Height = 0.5f;
    /// <summary>The ring's radius against the ship's own.</summary>
    private const float RingScale = 1.15f;
    /// <summary>How much of the ring lights up, either way from the hit (radians).</summary>
    private const float HalfArc = 0.5f;
    /// <summary>The band's width against the ring's radius.</summary>
    private const float BandWidth = 0.09f;
    private const int Segments = 24;
    private static readonly Color FlashColor = new(0.45f, 0.75f, 1f);
    private static readonly ArrayMesh ArcMesh = BuildArc();
    private static readonly StandardMaterial3D ArcMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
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
    /// Flashes the shield ring of <paramref name="ship"/> (about <paramref name="radius"/> m across) on the side
    /// facing <paramref name="from"/>, where the shot came from.
    /// </summary>
    public void Play(Node3D ship, float radius, Vector3 from)
    {
        _ship = ship;
        _radius = radius;
        _lastShipPosition = ship.GlobalPosition;
        var direction = (from - ship.GlobalPosition) with { Y = 0f };
        _direction = direction.LengthSquared() > 0.01f ? direction.Normalized() : Vector3.Forward;
        _batch = SpaceRenderer.Current?.Batch(ArcMesh, ArcMaterial);
        Place();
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
        Place();
        var fade = (1f - t) * (1f - t);
        _batch?.Add(GlobalTransform, FlashColor with { A = fade });
    }

    /// <summary>Round the ship, the middle of the lit piece towards the shot.</summary>
    private void Place()
    {
        var basis = Basis.LookingAt(_direction, Vector3.Up).Scaled(Vector3.One * _radius * RingScale);
        GlobalTransform = new Transform3D(basis, _lastShipPosition with { Y = Height });
    }

    /// <summary>
    /// The lit piece of a ring of radius 1 on the XZ plane, centred on −Z (forward): three rows of points (inner
    /// edge, middle, outer edge), the middle row bright, the edges dark, all fading towards the piece's ends.
    /// </summary>
    private static ArrayMesh BuildArc()
    {
        var vertices = new Vector3[(Segments + 1) * 3];
        var colors = new Color[vertices.Length];
        float[] radii = [1f - BandWidth, 1f, 1f + BandWidth];
        float[] rowGlow = [0f, 1f, 0f];
        for (var i = 0; i <= Segments; i++)
        {
            var u = i / (float)Segments * 2f - 1f; // −1 .. 1 along the piece
            var angle = u * HalfArc;
            var along = Mathf.Cos(u * Mathf.Pi / 2f); // 1 in the middle, 0 at the ends
            var direction = new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle));
            for (var row = 0; row < 3; row++)
            {
                vertices[i * 3 + row] = direction * radii[row];
                colors[i * 3 + row] = new Color(1f, 1f, 1f, rowGlow[row] * along * along);
            }
        }
        var indices = new int[Segments * 2 * 6];
        var n = 0;
        for (var i = 0; i < Segments; i++)
            for (var row = 0; row < 2; row++)
            {
                var a = i * 3 + row;
                var b = a + 1;
                var c = a + 3;
                var d = c + 1;
                indices[n++] = a; indices[n++] = c; indices[n++] = b;
                indices[n++] = b; indices[n++] = c; indices[n++] = d;
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
