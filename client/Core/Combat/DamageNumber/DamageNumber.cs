using Godot;

namespace SpaceMMO.Client.Combat;

/// <summary>Floating combat text over a ship ("-120", "Iska") that rises and fades.</summary>
[GlobalClass]
public partial class DamageNumber : Label3D
{
    private const float LifetimeSeconds = 1f;
    private const float RiseMeters = 5f;

    private Vector3 _start;
    private float _elapsed;

    public void Pop(Vector3 at, string text, Color color)
    {
        // A little sideways jitter keeps rapid hits from stacking into one unreadable number.
        _start = at + new Vector3((float)GD.RandRange(-1.5, 1.5), 3f, -8f);
        GlobalPosition = _start;
        Text = text;
        Modulate = color;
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
        GlobalPosition = _start + new Vector3(0f, 0f, -RiseMeters * t); // -Z is up on screen
        Modulate = Modulate with { A = 1f - t * t };
    }
}
