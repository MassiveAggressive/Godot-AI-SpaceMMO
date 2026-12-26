using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.UI;

namespace SpaceMMO.Client.Space;

/// <summary>
/// The text and bars that sit on top of space, drawn in 2D: every ship's hull and shield bars (above it on screen;
/// no shield bar when it carries no shield)
/// and name (below it), and the floating damage numbers. They used to be 3D quads and labels (several draw calls per
/// ship, and a label rebuilt its mesh whenever its color faded); in 2D Godot batches them, and they are drawn in
/// passes (all bars in one triangle array, then all outlines, then all texts) so that each pass stays one batch. Each text is shaped
/// once and kept (<see cref="Line"/>): shaping it again every frame cost more than drawing it.
/// <para>
/// Sizes are designed in metres, as the 3D versions were: seen from <see cref="ReferenceDistance"/> or closer they
/// keep the size they have from there, further away they shrink with the distance. Names are the exception: they
/// keep one size on screen however far the ship is (<see cref="NameFontSize"/>). Drawn after the camera has moved
/// (redraws run after all nodes have processed), so they sit exactly on the ships.
/// </para>
/// </summary>
[GlobalClass]
public partial class SpaceOverlay : Node2D
{
    /// <summary>Bars and names have their designed size seen from this far, and keep that size on screen closer in.</summary>
    private const float ReferenceDistance = 69f;
    /// <summary>Gap between the hull's edge and the bars above it / the name below it, in metres.</summary>
    private const float BarsGap = 1.2f;
    private const float NameGap = 0.5f;
    private const float HullHalfHeight = 1f;
    /// <summary>The bars, in metres: the fill and its dark back; the hull bar sits above the middle, the shield bar below.</summary>
    private const float BarWidth = 6f;
    private const float BarHeight = 0.45f;
    private const float BackWidth = 6.3f;
    private const float BackHeight = 0.7f;
    private const float BarOffset = 0.4f;
    /// <summary>Names, in pixels: the same for every ship, near or far.</summary>
    private const int NameFontSize = 12;
    private const int NameOutline = 3;
    private const float NumberSize = 1.76f;
    private const float NumberOutline = 0.48f;
    /// <summary>Text smaller than this many pixels is not drawn (far-away ships in the benchmark's overview).</summary>
    private const int MinFontSize = 5;
    /// <summary>Shaped texts not drawn for this many frames are dropped.</summary>
    private const ulong UnusedLineFrames = 600;

    private static readonly Color BackColor = new(0f, 0f, 0f, 0.7f);
    private static readonly Color HullColor = new(0.35f, 0.9f, 0.35f);
    private static readonly Color ShieldColor = new(0.3f, 0.65f, 1f);
    private static readonly Color NameOutlineColor = new(0f, 0f, 0f, 0.8f);
    private static readonly Color NumberOutlineColor = new(0f, 0f, 0f, 0.85f);

    private readonly List<Shown> _shown = [];
    private readonly List<(Vector2 At, int Size, DamageNumber Number)> _numbers = [];
    private readonly Dictionary<(string Text, int Size), Shaped> _lines = new();
    private readonly List<(string, int)> _stale = [];
    private Vector2[] _barPoints = [];
    private Color[] _barColors = [];
    private int[] _barIndices = [];
    private Font _font = null!;
    private ulong _frame;

    /// <summary>A shaped text, its size and the last frame it was drawn.</summary>
    private readonly record struct Shaped(TextLine Text, Vector2 Size, ulong Frame);

    /// <summary>A ship on screen this frame: where its bars and name go and how big they are (pixels per metre).</summary>
    private readonly record struct Shown(ShipView Ship, Vector2 Bars, Vector2 Name, float Scale, int FontSize);

    public override void _Ready()
    {
        _font = UiStyle.Font;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        _frame = Engine.GetProcessFrames();
        if (_frame % UnusedLineFrames == 0) DropUnusedLines();
        if (GetViewport().GetCamera3D() is not { } camera) return;
        var screen = GetViewportRect();
        var margin = screen.Grow(screen.Size.Y * 0.2f);
        // Pixels per metre at the reference distance, divided by the distance beyond it.
        var pixelsPerMetre = screen.Size.Y / (2f * Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2f));
        var view = camera.GlobalTransform;
        var up = view.Basis.Y;
        var eye = view.Origin;
        // World to screen in C#, without a call into the engine per point.
        var toClip = camera.GetCameraProjection() * new Projection(view.AffineInverse());
        var size = screen.Size;

        _shown.Clear();
        foreach (var ship in ShipView.Live)
        {
            var at = ship.WorldPosition;
            // How far the hull reaches up the screen: its length is foreshortened by the tilt, its height is not.
            var reach = ship.Radius * Mathf.Abs(up.Z) + HullHalfHeight * Mathf.Abs(up.Y);
            if (!ToScreen(toClip, at + up * reach, size, out var top) || !margin.HasPoint(top)) continue;
            if (!ToScreen(toClip, at - up * reach, size, out var bottom)) continue;
            var scale = pixelsPerMetre / Mathf.Max(eye.DistanceTo(at), ReferenceDistance);
            _shown.Add(new Shown(ship, top - new Vector2(0f, BarsGap * scale), bottom + new Vector2(0f, NameGap * scale),
                scale, NameFontSize));
        }

        var canvas = GetCanvasItem();
        DrawBars(canvas);
        DrawGathering(toClip, size);
        // All names have one size, so their glyphs share one texture: one batch for the outlines, one for the texts.
        foreach (var s in _shown)
        {
            var line = Line(s.Ship.DisplayName, s.FontSize);
            line.Text.DrawOutline(canvas, TopLeft(line, s.Name), NameOutline, NameOutlineColor);
        }
        foreach (var s in _shown)
        {
            var line = Line(s.Ship.DisplayName, s.FontSize);
            line.Text.Draw(canvas, TopLeft(line, s.Name), s.Ship.DisplayColor);
        }

        DrawWreckNames(canvas, toClip, size, up);

        _numbers.Clear();
        foreach (var number in DamageNumber.Live)
        {
            var at = number.WorldPosition;
            if (!ToScreen(toClip, at, size, out var point) || !margin.HasPoint(point)) continue;
            var fontSize = Mathf.RoundToInt(NumberSize * pixelsPerMetre / Mathf.Max(eye.DistanceTo(at), ReferenceDistance));
            if (fontSize >= MinFontSize) _numbers.Add((point, fontSize, number));
        }
        _numbers.Sort((a, b) => a.Size.CompareTo(b.Size));
        foreach (var (point, fontSize, number) in _numbers)
        {
            var line = Line(number.Text, fontSize);
            var outline = Mathf.Max(1, Mathf.RoundToInt(NumberOutline / NumberSize * fontSize));
            line.Text.DrawOutline(canvas, TopLeft(line, point), outline, NumberOutlineColor with { A = NumberOutlineColor.A * number.Color.A });
        }
        foreach (var (point, fontSize, number) in _numbers)
        {
            var line = Line(number.Text, fontSize);
            line.Text.Draw(canvas, TopLeft(line, point), number.Color);
        }
    }


    /// <summary>Under every wreck, whose ship it was.</summary>
    private void DrawWreckNames(Rid canvas, Projection toClip, Vector2 size, Vector3 up)
    {
        foreach (var box in LootBox.Wrecks)
        {
            if (box.WreckOf is not { } pilot || !ToScreen(toClip, box.GlobalPosition - up * box.ClickRadius, size, out var at)) continue;
            var line = Line($"Enkaz · {pilot}", NameFontSize);
            var corner = TopLeft(line, at + new Vector2(0f, line.Size.Y / 2f));
            line.Text.DrawOutline(canvas, corner, NameOutline, NameOutlineColor);
            line.Text.Draw(canvas, corner, UiStyle.Amber);
        }
    }

    /// <summary>Screen point of a world point; false when it is behind the camera.</summary>
    private static bool ToScreen(in Projection toClip, Vector3 point, Vector2 size, out Vector2 screen)
    {
        var clip = toClip * new Vector4(point.X, point.Y, point.Z, 1f);
        if (clip.W <= 0.0001f)
        {
            screen = default;
            return false;
        }
        screen = new Vector2((clip.X / clip.W * 0.5f + 0.5f) * size.X, (0.5f - clip.Y / clip.W * 0.5f) * size.Y);
        return true;
    }

    /// <summary>
    /// All bars in one call: per ship two dark backs, then (over every back) the two fills, as quads of one
    /// triangle array. The arrays keep their size while the number of ships on screen does.
    /// </summary>
    /// <summary>A ring filling round the box the player's ship is gathering, for as long as the server makes it wait.</summary>
    private void DrawGathering(Projection toClip, Vector2 size)
    {
        if (LootBox.Claimed is { GatherProgress: >= 0f } claimed) DrawRing(toClip, size, claimed, claimed.GatherProgress);
        // Ore being mined: its cycle.
        if (MiningBeam.Own is { } beam && IsInstanceValid(beam.Rock)) DrawRing(toClip, size, beam.Rock, beam.Progress);
    }

    private void DrawRing(Projection toClip, Vector2 size, LootBox box, float progress)
    {
        if (!ToScreen(toClip, box.GlobalPosition, size, out var at)) return;
        const float radius = 18f;
        var color = box.OreId != 0 ? Colors.White : new Color(0.35f, 1f, 0.7f);
        DrawArc(at, radius, 0f, Mathf.Tau, 48, BackColor, 5f, true);
        DrawArc(at, radius, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * progress, 48, color, 3f, true);
    }

    private void DrawBars(Rid canvas)
    {
        var count = _shown.Count;
        if (count == 0) return;
        var quads = count * 4;
        if (_barPoints.Length != quads * 4)
        {
            _barPoints = new Vector2[quads * 4];
            _barColors = new Color[quads * 4];
            _barIndices = new int[quads * 6];
            for (var q = 0; q < quads; q++)
            {
                var v = q * 4;
                var i = q * 6;
                _barIndices[i] = v;
                _barIndices[i + 1] = v + 1;
                _barIndices[i + 2] = v + 2;
                _barIndices[i + 3] = v;
                _barIndices[i + 4] = v + 2;
                _barIndices[i + 5] = v + 3;
            }
        }
        for (var n = 0; n < count; n++)
        {
            var s = _shown[n];
            var hull = s.Bars - new Vector2(0f, BarOffset * s.Scale);
            var shield = s.Bars + new Vector2(0f, BarOffset * s.Scale);
            var backW = BackWidth * s.Scale / 2f;
            var backH = BackHeight * s.Scale / 2f;
            Quad(n * 2, hull.X - backW, hull.Y - backH, hull.X + backW, hull.Y + backH, BackColor);
            // No shield fitted: no shield bar (an empty quad), the hull bar stays where it is.
            var shieldWidth = s.Ship.Stats.MaxShield > 0 ? 1f : 0f;
            Quad(n * 2 + 1, shield.X - backW * shieldWidth, shield.Y - backH, shield.X + backW * shieldWidth, shield.Y + backH, BackColor);
            var left = hull.X - BarWidth * s.Scale / 2f;
            var width = BarWidth * s.Scale;
            var fillH = BarHeight * s.Scale / 2f;
            Quad(count * 2 + n * 2, left, hull.Y - fillH, left + width * s.Ship.HullFraction, hull.Y + fillH, HullColor);
            Quad(count * 2 + n * 2 + 1, left, shield.Y - fillH, left + width * s.Ship.ShieldFraction * shieldWidth, shield.Y + fillH, ShieldColor);
        }
        RenderingServer.CanvasItemAddTriangleArray(canvas, _barIndices, _barPoints, _barColors);
    }

    private void Quad(int quad, float left, float top, float right, float bottom, Color color)
    {
        var v = quad * 4;
        _barPoints[v] = new Vector2(left, top);
        _barPoints[v + 1] = new Vector2(right, top);
        _barPoints[v + 2] = new Vector2(right, bottom);
        _barPoints[v + 3] = new Vector2(left, bottom);
        _barColors[v] = _barColors[v + 1] = _barColors[v + 2] = _barColors[v + 3] = color;
    }

    /// <summary>The text shaped at this size, shaped on first use and kept while it is drawn.</summary>
    private Shaped Line(string text, int size)
    {
        if (_lines.TryGetValue((text, size), out var entry))
        {
            if (entry.Frame != _frame) _lines[(text, size)] = entry with { Frame = _frame };
            return entry;
        }
        var line = new TextLine();
        line.AddString(text, _font, size);
        entry = new Shaped(line, line.GetSize(), _frame);
        _lines[(text, size)] = entry;
        return entry;
    }

    private void DropUnusedLines()
    {
        _stale.Clear();
        foreach (var (key, entry) in _lines)
            if (_frame - entry.Frame > UnusedLineFrames) _stale.Add(key);
        foreach (var key in _stale) _lines.Remove(key);
    }

    /// <summary>Where a line goes so that it is centered on <paramref name="center"/> both ways.</summary>
    private static Vector2 TopLeft(in Shaped line, Vector2 center) => center - line.Size / 2f;
}
