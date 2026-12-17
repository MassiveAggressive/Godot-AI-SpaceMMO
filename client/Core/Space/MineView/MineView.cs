using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.UI;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.Space;

/// <summary>
/// A mine lying in space on the ships' plane, right where it was laid: a dark spiked core with a ring in the
/// mine's colour (red blast, blue slowing). While it arms the ring blinks fast and dim; once armed it glows and
/// slowly pulses. Purely visual: the server decides when it goes off. Drawn in batches shared by all mines
/// (<see cref="SpaceRenderer"/>).
/// </summary>
[GlobalClass]
public partial class MineView : Node3D
{
    /// <summary>How far below the ships' plane mines lie: none, so a mine shows right where it was laid (seen from the slanted camera a lower one looked off).</summary>
    public const float Depth = 0f;
    private const float CoreRadius = 1.1f;

    private static Mesh? _core;
    private static Mesh? _spike;
    private static Mesh? _ring;
    private static StandardMaterial3D? _coreMaterial;
    private static StandardMaterial3D? _glowMaterial;

    private InstanceBatch? _coreBatch;
    private InstanceBatch? _spikeBatch;
    private InstanceBatch? _ringBatch;
    private float _phase;
    private Color _color;

    public int MineId { get; set; }
    public AmmoType Type { get; set; }
    /// <summary>Server time when it arms.</summary>
    public long ArmedAtMs { get; set; }

    public override void _Ready()
    {
        _core ??= new SphereMesh { Radius = CoreRadius, Height = CoreRadius * 2f, RadialSegments = 12, Rings = 6 };
        _spike ??= new CylinderMesh { TopRadius = 0f, BottomRadius = 0.25f, Height = 0.9f, RadialSegments = 6, Rings = 1 };
        _ring ??= new TorusMesh { InnerRadius = 1.9f, OuterRadius = 2.2f, Rings = 24, RingSegments = 6 };
        _coreMaterial ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.22f, 0.24f, 0.28f),
            Metallic = 0.7f,
            Roughness = 0.35f,
        };
        _glowMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
        };
        _coreBatch = SpaceRenderer.Current?.Batch(_core, _coreMaterial);
        _spikeBatch = SpaceRenderer.Current?.Batch(_spike, _glowMaterial);
        _ringBatch = SpaceRenderer.Current?.Batch(_ring, _glowMaterial);
        _color = QuickAction.MineColor(Type);
        _phase = GD.Randf() * Mathf.Tau;
    }

    public override void _Process(double delta)
    {
        _phase += (float)delta;
        var at = GlobalTransform;
        var armed = NetworkClient.Instance.FrameServerMs >= ArmedAtMs;
        var glow = armed
            ? 0.75f + 0.25f * Mathf.Sin(_phase * 2.5f)
            : Mathf.Sin(_phase * 14f) > 0f ? 0.45f : 0.12f;
        var spin = new Basis(Vector3.Up, _phase * 0.6f);

        _coreBatch?.Add(at * new Transform3D(spin, Vector3.Zero));
        _ringBatch?.Add(at, _color with { A = glow });
        for (var i = 0; i < 6; i++)
        {
            var around = spin * new Basis(Vector3.Up, i * Mathf.Tau / 6f);
            // Lying flat, pointing out of the core.
            var spike = new Transform3D(around * new Basis(Vector3.Right, -Mathf.Pi / 2f), around * new Vector3(0f, 0f, -(CoreRadius + 0.35f)));
            _spikeBatch?.Add(at * spike, _color with { A = Mathf.Max(glow, 0.35f) });
        }
    }
}
