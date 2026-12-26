using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// What everyone sees of a ship getting ready to warp: rings of light that keep closing in on it, one after another.
/// It goes with its ship. Where the ship comes out the same runs backwards for a while: rings leave the ship and fade. When the ship sets off (<see cref="Burst"/>) one ring flies apart where it was and fades.
/// </summary>
public partial class WarpGlow : Node3D
{
    private const int Rings = 3;
    /// <summary>How long a ring takes from the outside to the ship.</summary>
    private const float CloseInSeconds = 1.1f;
    private const float BurstSeconds = 0.45f;
    private const float ArrivalSeconds = WarpRules.ArrivalMs / 1000f;
    /// <summary>The new map is built in the frame the ship arrives; that long frame must not swallow the rings.</summary>
    private const float LongestStep = 0.05f;
    /// <summary>Where a ring starts and ends, relative to the ship's radius.</summary>
    private const float Outside = 2.6f, Inside = 0.7f, BurstOutside = 4.5f;

    private static readonly Color Light = new(0.45f, 0.85f, 1f);
    private static readonly TorusMesh RingMesh = new() { InnerRadius = 0.94f, OuterRadius = 1f, Rings = 64, RingSegments = 4 };

    private readonly MeshInstance3D[] _rings = new MeshInstance3D[Rings];
    private readonly StandardMaterial3D[] _materials = new StandardMaterial3D[Rings];
    private float _radius = 5f;
    private float _time;
    private bool _bursting;
    private bool _arriving;

    /// <summary>Rings around <paramref name="ship"/>, as its child.</summary>
    public static WarpGlow Around(ShipView ship, bool arriving = false)
    {
        var glow = new WarpGlow { _radius = ship.Radius, _arriving = arriving, Name = "WarpGlow" };
        ship.AddChild(glow);
        return glow;
    }

    /// <summary>The flash a ship of this size leaves where it set off.</summary>
    public static void Burst(Node parent, Vector3 at, float radius)
    {
        var glow = new WarpGlow { _radius = radius, _bursting = true };
        parent.AddChild(glow);
        glow.GlobalPosition = at;
    }

    public override void _Ready()
    {
        for (var i = 0; i < Rings; i++)
        {
            _materials[i] = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            };
            _rings[i] = new MeshInstance3D
            {
                Mesh = RingMesh, MaterialOverride = _materials[i],
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_rings[i]);
        }
        Show(0f);
    }

    public override void _Process(double delta)
    {
        _time += _arriving ? Mathf.Min((float)delta, LongestStep) : (float)delta;
        if (_bursting && _time >= BurstSeconds || _arriving && _time >= ArrivalSeconds)
        {
            QueueFree();
            return;
        }
        Show(_time);
    }

    private void Show(float time)
    {
        for (var i = 0; i < Rings; i++)
        {
            float size, strength;
            if (_bursting)
            {
                var way = Mathf.Clamp(time / BurstSeconds - i * 0.12f, 0f, 1f);
                size = Mathf.Lerp(Inside, BurstOutside, 1f - (1f - way) * (1f - way));
                strength = 1f - way;
            }
            else
            {
                // An arrival is getting ready played backwards, down to its beginning.
                var played = _arriving ? Mathf.Max(0f, ArrivalSeconds - time) : time;
                var way = Mathf.PosMod(played / CloseInSeconds + i / (float)Rings, 1f);
                size = Mathf.Lerp(Outside, Inside, way);
                strength = Mathf.Sin(way * Mathf.Pi) * 0.8f * Mathf.Min(1f, _arriving ? played / ArrivalSeconds * 1.5f : played * 3f);
            }
            _rings[i].Scale = Vector3.One * (size * _radius);
            _materials[i].AlbedoColor = Light with { A = strength };
        }
    }
}
