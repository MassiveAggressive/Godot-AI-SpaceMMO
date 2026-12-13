using Godot;
using SpaceMMO.Client.Dev;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Space;

/// <summary>
/// Tilted camera that follows a target smoothly and zooms in and out. Zoomed out it looks down at
/// <see cref="FarPitchDegrees"/>; zooming in also lowers it toward <see cref="NearPitchDegrees"/>, so close up the
/// ship is seen from behind and above. The zoom eases to each wheel step. Also turns a screen point into a point on
/// the game plane (y = 0).
/// </summary>
[GlobalClass]
public partial class SpaceCamera : Camera3D
{
    /// <summary>Angle below the horizon fully zoomed out, in degrees (90 = straight down).</summary>
    [Export(PropertyHint.Range, "20,90")] public float FarPitchDegrees { get; set; } = 45f;
    /// <summary>
    /// Angle below the horizon fully zoomed in. Keep the top of the view (half the field of view, 25°, above this)
    /// below the horizon, or ships beyond the server's view radius would show at the top of the screen.
    /// </summary>
    [Export(PropertyHint.Range, "20,90")] public float NearPitchDegrees { get; set; } = 30f;
    /// <summary>Distance the camera is heading for (each wheel step changes it).</summary>
    [Export] public float Distance { get; set; } = 60f;
    /// <summary>Higher reaches a new zoom faster.</summary>
    [Export] public float ZoomSharpness { get; set; } = 12f;
    /// <summary>Fully zoomed in, a starter ship fills most of the screen height.</summary>
    [Export] public float MinDistance { get; set; } = 12f;
    /// <summary>
    /// Fully zoomed out, a starter ship (about 8.5 m long) still spans about an eighth of the screen height. Must
    /// keep the screen corners within the server's view radius (260 m, <c>InterestSettings</c>), or ships would pop
    /// in and out on screen: at 45° the far corners are about 140 m from the ship.
    /// </summary>
    [Export] public float MaxDistance { get; set; } = 65f;
    /// <summary>Higher follows more tightly.</summary>
    [Export] public float FollowSharpness { get; set; } = 10f;

    private Node3D? _target;
    private float _shownDistance = -1f;
    private Vector3 _focus = new(WorldConfig.MapWidth / 2f, 0f, WorldConfig.MapHeight / 2f);

    /// <summary>Debug builds with <c>--zoom=metres</c> start at that distance (screenshot tests).</summary>
    public override void _Ready()
    {
        if (OS.IsDebugBuild() && float.TryParse(CommandLine.Value("zoom"), System.Globalization.CultureInfo.InvariantCulture, out var zoom))
            Distance = Mathf.Clamp(zoom, MinDistance, MaxDistance);
        _shownDistance = Distance;
    }

    /// <summary>The current angle below the horizon, in degrees.</summary>
    public float PitchDegrees => PitchAt(_shownDistance < 0f ? Distance : _shownDistance);

    /// <summary>Zoom share (0 fully in, 1 fully out) on a log scale, so every wheel step tilts about as much.</summary>
    private float PitchAt(float distance)
    {
        var t = Mathf.InverseLerp(Mathf.Log(MinDistance), Mathf.Log(MaxDistance), Mathf.Log(distance));
        t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp(t, 0f, 1f));
        return Mathf.Lerp(NearPitchDegrees, FarPitchDegrees, t);
    }

    /// <summary>The point on the game plane the camera looks at (it trails a moving target a little).</summary>
    public Vector3 Focus => _focus;

    public void Follow(Node3D? target)
    {
        _target = target;
        if (target is not null) _focus = target.GlobalPosition with { Y = 0f };
    }

    /// <summary>Multiplies the distance; below 1 zooms in.</summary>
    public void Zoom(float factor) => Distance = Mathf.Clamp(Distance * factor, MinDistance, MaxDistance);

    public override void _Process(double delta)
    {
        if (_target is not null && IsInstanceValid(_target))
        {
            var weight = 1f - Mathf.Exp(-FollowSharpness * (float)delta);
            _focus = _focus.Lerp(_target.GlobalPosition with { Y = 0f }, weight);
        }

        if (_shownDistance < 0f) _shownDistance = Distance;
        _shownDistance = Mathf.Lerp(_shownDistance, Distance, 1f - Mathf.Exp(-ZoomSharpness * (float)delta));

        var pitch = Mathf.DegToRad(PitchDegrees);
        GlobalPosition = _focus + new Vector3(0f, Mathf.Sin(pitch), Mathf.Cos(pitch)) * _shownDistance;
        LookAt(_focus, PitchDegrees >= 89.9f ? Vector3.Forward : Vector3.Up);
    }

    /// <summary>Where the ray under <paramref name="screenPoint"/> hits the game plane, or null if it misses.</summary>
    public Vector3? ScreenToGround(Vector2 screenPoint)
    {
        var origin = ProjectRayOrigin(screenPoint);
        var normal = ProjectRayNormal(screenPoint);
        if (Mathf.Abs(normal.Y) < 1e-5f) return null;
        var t = -origin.Y / normal.Y;
        return t < 0f ? null : origin + normal * t;
    }
}
