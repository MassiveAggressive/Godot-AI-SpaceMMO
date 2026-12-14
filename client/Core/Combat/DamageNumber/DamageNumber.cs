using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Combat;

/// <summary>
/// Floating combat text over a ship ("-120", "Iska") that rises and fades. Only its place and look live here;
/// <see cref="SpaceOverlay"/> draws it in 2D with the other texts in one batch.
/// </summary>
[GlobalClass]
public partial class DamageNumber : Node3D
{
    private const float LifetimeSeconds = 1f;
    private const float RiseMeters = 5f;

    /// <summary>The numbers in the scene tree, for <see cref="SpaceOverlay"/>.</summary>
    public static IReadOnlyList<DamageNumber> Live => LiveNumbers;
    private static readonly List<DamageNumber> LiveNumbers = [];

    public string Text { get; private set; } = "";
    /// <summary>Its color; the alpha fades out.</summary>
    public Color Color { get; private set; } = Colors.White;
    /// <summary>Where it is, in world space (read without asking the engine).</summary>
    public Vector3 WorldPosition { get; private set; }

    private Vector3 _start;
    private float _elapsed;

    public override void _EnterTree() => LiveNumbers.Add(this);

    public override void _ExitTree() => LiveNumbers.Remove(this);

    public void Pop(Vector3 at, string text, Color color)
    {
        // A little sideways jitter keeps rapid hits from stacking into one unreadable number.
        _start = at + new Vector3((float)GD.RandRange(-1.5, 1.5), 3f, -8f);
        GlobalPosition = WorldPosition = _start;
        Text = text;
        Color = color;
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
        GlobalPosition = WorldPosition = _start + new Vector3(0f, 0f, -RiseMeters * t); // -Z is up on screen
        Color = Color with { A = 1f - t * t };
    }
}
