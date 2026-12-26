using System;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The way between two maps, when the ship is on neither: light streaming past over the whole screen, with where it goes and
/// how long it still takes. It comes in fast, stays until the Welcome on the new map (on another server too) and then clears.
/// Behind every window, and it lets the mouse through.
/// </summary>
[GlobalClass]
public partial class WarpView : Control
{
    private const int Streaks = 150;
    private const float FadeInSeconds = 0.25f, FadeOutSeconds = 0.45f;
    private static readonly Color Back = new(0.006f, 0.012f, 0.026f);
    private static readonly Color Light = new(0.6f, 0.88f, 1f);

    private readonly (float Angle, float Start, float Speed, float Width)[] _streaks = new (float, float, float, float)[Streaks];
    private Label _text = null!;
    private float _shown;
    private float _time;
    /// <summary>The last warp under way, still named while the view clears.</summary>
    private WarpStatePacket _warp;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        var random = new Random(7);
        for (var i = 0; i < Streaks; i++)
            _streaks[i] = (random.NextSingle() * Mathf.Tau, random.NextSingle(), 0.5f + random.NextSingle() * 0.9f, 0.6f + random.NextSingle() * 1.6f);
        _text = UiKit.Label(size: 18, color: UiStyle.Heading);
        _text.HorizontalAlignment = HorizontalAlignment.Center;
        _text.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        (_text.OffsetTop, _text.OffsetBottom) = (-190, -130);
        _text.GrowHorizontal = GrowDirection.Both;
        AddChild(_text);
    }

    public override void _Process(double delta)
    {
        var net = NetworkClient.Instance;
        var travelling = net.Warp.Phase == WarpPhase.Travelling;
        if (travelling) _warp = net.Warp;
        _shown = Mathf.MoveToward(_shown, travelling ? 1f : 0f, (float)delta / (travelling ? FadeInSeconds : FadeOutSeconds));
        Visible = _shown > 0f;
        if (!Visible) return;
        _time += (float)delta;
        var left = Mathf.Max(0.0, _warp.EndMs - net.ServerNowMs);
        _text.Text = $"{MapCatalog.Get(_warp.MapId).Name} · {TowerDefinition.NameOf(_warp.Tower)}\n" + (travelling ? $"{Mathf.CeilToInt(left / 1000.0)} sn" : "");
        _text.Modulate = Colors.White with { A = _shown };
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Back with { A = _shown });
        var middle = Size / 2f;
        var reach = middle.Length();
        foreach (var (angle, start, speed, width) in _streaks)
        {
            // Slow in the middle, faster and longer toward the edges, as things flown past.
            var way = Mathf.PosMod(start + _time * speed, 1f);
            var near = way * way * way;
            var direction = Vector2.FromAngle(angle);
            var from = middle + direction * (reach * (0.05f + near));
            var to = middle + direction * (reach * (0.05f + near * 1.25f + 0.01f));
            DrawLine(from, to, Light with { A = Mathf.Min(1f, way * 1.6f) * 0.75f * _shown }, width, true);
        }
    }
}
