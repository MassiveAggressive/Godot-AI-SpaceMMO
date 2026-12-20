using Godot;
using SpaceMMO.Client.Net;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Shows the plane the ships fly on and where the player's ship was sent: a faint grid on the game plane around
/// the camera's focus (minor lines every <see cref="CellSize"/> m, brighter ones every <see cref="MajorEvery"/>
/// cells, fading out toward the edge of the view), and, after a click (or while the pointer steers), a marker on the
/// point clicked with a line from the ship to it. The marker is amber while the ship is on its way, turns green when
/// the ship has stopped on it (within <see cref="ArrivedWithin"/> m) and red when it stopped elsewhere; a green marker
/// fades after <see cref="ShowArrivedSeconds"/>. Drawn over the ships (no depth test) so the ship's middle can be
/// checked against it. Purely visual.
/// </summary>
[GlobalClass]
public partial class MoveGuide : Node3D
{
    /// <summary>Side of a grid cell, in metres.</summary>
    public const float CellSize = 5f;
    /// <summary>Every this many cells a brighter line.</summary>
    public const int MajorEvery = 5;
    /// <summary>The grid fades out this far from the camera's focus (metres).</summary>
    private const float GridRadius = 170f;
    private const float MarkerRadius = 1.4f;
    private const float RingWidth = 0.18f;
    /// <summary>A stopped ship this close to the marker (metres) is on it.</summary>
    public const float ArrivedWithin = 0.05f;
    private const double ShowArrivedSeconds = 2.0;

    private static readonly Color Underway = new(1f, 0.75f, 0.25f, 0.95f);
    private static readonly Color Arrived = new(0.35f, 1f, 0.5f, 0.95f);
    private static readonly Color Missed = new(1f, 0.3f, 0.3f, 0.95f);

    [Export] public Camera3D Camera { get; set; } = null!;
    [Export] public EntityManager Entities { get; set; } = null!;

    private MeshInstance3D _grid = null!;
    private MeshInstance3D _marks = null!;
    private ImmediateMesh _mesh = null!;
    private ShaderMaterial _gridMaterial = null!;
    private GameVector? _target;
    private double _arrivedFor;

    public override void _Ready()
    {
        ProcessPriority = 110; // after the ships and the camera have moved this frame

        _gridMaterial = new ShaderMaterial { Shader = new Shader { Code = GridShader }, RenderPriority = -1 };
        _gridMaterial.SetShaderParameter("cell", CellSize);
        _gridMaterial.SetShaderParameter("major", (float)MajorEvery);
        _gridMaterial.SetShaderParameter("radius", GridRadius);
        _grid = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(GridRadius * 2.4f, GridRadius * 2.4f) },
            MaterialOverride = _gridMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_grid);

        _mesh = new ImmediateMesh();
        _marks = new MeshInstance3D
        {
            Mesh = _mesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                NoDepthTest = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                RenderPriority = 10,
            },
            // The marks move with the ship every frame: never cull them by an old box.
            ExtraCullMargin = 16384f,
        };
        AddChild(_marks);
    }

    /// <summary>The ship was sent to <paramref name="target"/> (a click, a steer, a box to collect).</summary>
    public void Mark(GameVector target)
    {
        _target = target;
        _arrivedFor = 0;
    }

    public override void _Process(double delta)
    {
        var inGame = NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;
        _grid.Visible = inGame;
        if (inGame && Camera is not null)
        {
            // The grid stays put in the world (the shader draws it from world positions); only the plane follows
            // where the camera looks.
            var eye = Camera.GlobalPosition;
            var forward = -Camera.GlobalBasis.Z;
            var focus = forward.Y < -0.01f ? eye + forward * (-eye.Y / forward.Y) : eye with { Y = 0f };
            _grid.GlobalPosition = new Vector3(focus.X, 0f, focus.Z);
            _gridMaterial.SetShaderParameter("center", _grid.GlobalPosition);
        }
        DrawMarks(inGame ? Entities?.PlayerShip : null, delta);
    }

    private void DrawMarks(ShipView? ship, double delta)
    {
        _mesh.ClearSurfaces();
        if (ship is null || _target is not { } target) return;
        var position = ship.GamePosition;
        var distance = GameVector.Distance(position, target);
        var stopped = GameVector.Distance(position, ship.Destination) < 0.001f;
        var color = !stopped ? Underway : distance <= ArrivedWithin ? Arrived : Missed;
        if (stopped && distance <= ArrivedWithin)
        {
            _arrivedFor += delta;
            if (_arrivedFor >= ShowArrivedSeconds + 0.5)
            {
                _target = null;
                return;
            }
            var fade = (float)Mathf.Clamp(1.0 - (_arrivedFor - ShowArrivedSeconds) / 0.5, 0.0, 1.0);
            color.A *= fade;
        }
        else _arrivedFor = 0;

        var center = WorldCoords.ToGodot(target, 0.02f);
        // The ring and a small dot in its middle.
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        const int segments = 48;
        for (var i = 0; i < segments; i++)
        {
            var a0 = Mathf.Tau * i / segments;
            var a1 = Mathf.Tau * (i + 1) / segments;
            var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Quad(center + d0 * (MarkerRadius - RingWidth), center + d0 * MarkerRadius,
                center + d1 * MarkerRadius, center + d1 * (MarkerRadius - RingWidth), color);
            Triangle(center, center + d0 * 0.16f, center + d1 * 0.16f, color);
        }
        _mesh.SurfaceEnd();

        // A cross through the middle and the line from the ship to the point (one pixel wide at any zoom).
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        var cross = MarkerRadius * 1.5f;
        Line(center + new Vector3(-cross, 0f, 0f), center + new Vector3(cross, 0f, 0f), color);
        Line(center + new Vector3(0f, 0f, -cross), center + new Vector3(0f, 0f, cross), color);
        Line(WorldCoords.ToGodot(position, 0.02f), center, color with { A = color.A * 0.8f });
        _mesh.SurfaceEnd();
    }

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        Triangle(a, b, c, color);
        Triangle(a, c, d, color);
    }

    private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        foreach (var point in new[] { a, b, c })
        {
            _mesh.SurfaceSetColor(color);
            _mesh.SurfaceAddVertex(point);
        }
    }

    private void Line(Vector3 a, Vector3 b, Color color)
    {
        _mesh.SurfaceSetColor(color);
        _mesh.SurfaceAddVertex(a);
        _mesh.SurfaceSetColor(color);
        _mesh.SurfaceAddVertex(b);
    }

    /// <summary>
    /// Anti-aliased lines about a pixel wide from world positions; minor lines fade where they would crowd the
    /// screen, everything fades toward <c>radius</c> from the focus. Added on top of the dark space.
    /// </summary>
    private const string GridShader = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

        uniform vec3 line_color : source_color = vec3(0.35, 0.6, 1.0);
        uniform float cell = 5.0;
        uniform float major = 5.0;
        uniform float radius = 170.0;
        uniform vec3 center = vec3(0.0);
        uniform float strength = 0.16;

        varying vec3 world;

        void vertex() {
            world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        float grid_line(vec2 p, float size) {
            vec2 width = fwidth(p);
            vec2 g = abs(fract(p / size - 0.5) - 0.5) * size;
            vec2 l = 1.0 - clamp(g / max(width, vec2(1e-4)), 0.0, 1.0);
            return max(l.x, l.y);
        }

        void fragment() {
            vec2 p = world.xz;
            float pixel = max(fwidth(p).x, fwidth(p).y);
            float minor_fade = 1.0 - smoothstep(cell * 0.12, cell * 0.3, pixel);
            float minor = grid_line(p, cell) * 0.55 * minor_fade;
            float big = grid_line(p, cell * major);
            float fade = 1.0 - smoothstep(radius * 0.55, radius, distance(p, center.xz));
            ALBEDO = line_color;
            ALPHA = max(minor, big) * strength * fade;
        }
        """;
}
