using System.Linq;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// What the player just gained (experience, credits, Eter, collected materials), one line each near the top of the
/// screen, without a panel behind. Lines fade after a while; past <see cref="MaxLines"/> a new line pushes the oldest
/// out at the top.
/// </summary>
[GlobalClass]
public partial class GainFeed : VBoxContainer
{
    public const int MaxLines = 6;
    private const double ShowSeconds = 4.0;
    private const double FadeSeconds = 0.6;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 0);
    }

    public void Add(string text, Color color)
    {
        var line = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        line.AddThemeFontSizeOverride("font_size", 18);
        line.AddThemeColorOverride("font_color", color);
        line.AddThemeColorOverride("font_outline_color", Colors.Black);
        line.AddThemeConstantOverride("outline_size", 6);
        line.SetMeta("left", ShowSeconds);
        AddChild(line);
        var lines = GetChildren().OfType<Label>().Where(l => !l.IsQueuedForDeletion()).ToList();
        for (var i = 0; i < lines.Count - MaxLines; i++) lines[i].QueueFree();
    }

    public override void _Process(double delta)
    {
        foreach (var line in GetChildren().OfType<Label>())
        {
            var left = line.GetMeta("left").AsDouble() - delta;
            line.SetMeta("left", left);
            if (left <= 0) line.QueueFree();
            else line.Modulate = line.Modulate with { A = (float)Mathf.Min(1.0, left / FadeSeconds) };
        }
    }
}
