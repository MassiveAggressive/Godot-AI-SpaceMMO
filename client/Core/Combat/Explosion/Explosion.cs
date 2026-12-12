using Godot;

namespace SpaceMMO.Client.Combat;

/// <summary>A placeholder explosion: a glowing sphere that swells and fades. Purely visual.</summary>
[GlobalClass]
public partial class Explosion : MeshInstance3D
{
    private const float LifetimeSeconds = 0.6f;

    private float _size = 1f;
    private float _elapsed;
    private StandardMaterial3D _material = null!;

    public void Play(Vector3 at, float size)
    {
        GlobalPosition = at with { Y = 1f };
        _size = size;
        _material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1f, 0.7f, 0.3f),
        };
        MaterialOverride = _material;
        Scale = Vector3.One * 0.2f * _size;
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
        Scale = Vector3.One * _size * (0.2f + 1.3f * Mathf.Sqrt(t));
        _material.AlbedoColor = new Color(1f, 0.75f - 0.45f * t, 0.3f - 0.25f * t, 1f - t);
    }
}
