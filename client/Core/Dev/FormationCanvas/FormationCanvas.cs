using System;
using Godot;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// The formation editor's drawing board: a top view in metres (X to the right, Y forward, the ship's nose up) with
/// a 1 m grid, the ship's outline and the drones as numbered discs. Drag a drone to move it (snapped to
/// <see cref="Snap"/>); with <see cref="Mirror"/> its mirror image on the other side follows. Arrow keys nudge the
/// selected drone. Reports each finished change with <see cref="Edited"/>.
/// </summary>
[GlobalClass]
public partial class FormationCanvas : Control
{
    /// <summary>Metres from the centre to the nearest edge of the board.</summary>
    private const float Reach = 16f;
    private const float DroneRadius = 1.1f;
    /// <summary>The showroom's goliath_solace, the ship the distances are made for: 6 m wide, 7.9 m long.</summary>
    private static readonly Vector2 ShipSize = new(6f, 7.9f);

    private static readonly Color Back = new(0.05f, 0.06f, 0.09f);
    private static readonly Color Minor = new(1f, 1f, 1f, 0.06f);
    private static readonly Color Major = new(1f, 1f, 1f, 0.16f);
    private static readonly Color Axis = new(0.4f, 0.75f, 1f, 0.35f);
    private static readonly Color Ship = new(0.6f, 0.68f, 0.8f);
    private static readonly Color Drone = new(1f, 0.72f, 0.3f);
    private static readonly Color Picked = new(0.45f, 0.95f, 1f);

    private Vector2[] _places = [];
    private int _dragPartner = -1;
    private Vector2 _grab;
    private bool _dragging;

    /// <summary>The drones' places in metres; set to show another layout.</summary>
    public Vector2[] Places
    {
        get => _places;
        set
        {
            _places = value;
            Selected = Math.Min(Selected, _places.Length - 1);
            QueueRedraw();
        }
    }

    public int Selected { get; private set; } = -1;
    /// <summary>Grid step (m) drones snap to when moved; 0 moves them freely.</summary>
    public float Snap { get; set; } = 0.25f;
    public bool Mirror { get; set; } = true;

    /// <summary>A drone was moved (drag finished, or a nudge).</summary>
    public event Action? Edited;
    /// <summary>The selection or the selected drone's place changed (also while dragging).</summary>
    public event Action? SelectionChanged;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        ClipContents = true;
        Resized += QueueRedraw;
    }

    /// <summary>
    /// Moves the selected drone to <paramref name="place"/> (its mirror image follows when mirroring), snapped to the
    /// grid unless <paramref name="snap"/> is false (typed coordinates stay as typed).
    /// </summary>
    public void MoveSelected(Vector2 place, bool snap = true)
    {
        if (Selected < 0) return;
        var partner = Mirror ? PartnerOf(Selected) : -1;
        Put(Selected, partner, place, snap);
        Edited?.Invoke();
    }

    public void Select(int index)
    {
        Selected = index;
        SelectionChanged?.Invoke();
        QueueRedraw();
    }

    private float Scale => Mathf.Min(Size.X, Size.Y) / (2f * Reach);

    private Vector2 ToScreen(Vector2 metres) => Size / 2f + new Vector2(metres.X, -metres.Y) * Scale;

    private Vector2 ToMetres(Vector2 screen)
    {
        var local = (screen - Size / 2f) / Scale;
        return new Vector2(local.X, -local.Y);
    }

    public override void _Draw()
    {
        if (Size.X < 10 || Size.Y < 10) return; // not laid out yet
        DrawRect(new Rect2(Vector2.Zero, Size), Back);
        var half = Size / 2f / Scale; // metres from the centre to each edge
        for (var m = -Mathf.Ceil(half.X); m <= half.X; m++)
            DrawLine(ToScreen(new Vector2(m, -half.Y)), ToScreen(new Vector2(m, half.Y)), m == 0 ? Axis : (int)m % 5 == 0 ? Major : Minor);
        for (var m = -Mathf.Ceil(half.Y); m <= half.Y; m++)
            DrawLine(ToScreen(new Vector2(-half.X, m)), ToScreen(new Vector2(half.X, m)), m == 0 ? Axis : (int)m % 5 == 0 ? Major : Minor);

        // The ship: its outline and an arrow to the nose.
        var corner = ToScreen(new Vector2(-ShipSize.X / 2f, ShipSize.Y / 2f));
        DrawRect(new Rect2(corner, ShipSize * Scale), Ship with { A = 0.15f });
        DrawRect(new Rect2(corner, ShipSize * Scale), Ship, false, 2f);
        DrawColoredPolygon(
        [
            ToScreen(new Vector2(0f, ShipSize.Y / 2f - 0.3f)),
            ToScreen(new Vector2(1.4f, ShipSize.Y / 2f - 2.6f)),
            ToScreen(new Vector2(-1.4f, ShipSize.Y / 2f - 2.6f)),
        ], Ship);

        var font = GetThemeDefaultFont();
        for (var i = 0; i < _places.Length; i++)
        {
            var at = ToScreen(_places[i]);
            var color = i == Selected ? Picked : Drone;
            DrawCircle(at, DroneRadius * Scale, color with { A = 0.85f });
            if (i == Selected) DrawArc(at, DroneRadius * Scale + 3f, 0, Mathf.Tau, 32, Colors.White, 2f);
            var label = (i + 1).ToString();
            var size = font.GetStringSize(label, HorizontalAlignment.Left, -1, 14);
            DrawString(font, at + new Vector2(-size.X / 2f, 5f), label, HorizontalAlignment.Left, -1, 14, Colors.Black);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when button.Pressed:
            {
                GrabFocus();
                var at = ToMetres(button.Position);
                var hit = -1;
                var best = DroneRadius * 1.4f;
                for (var i = 0; i < _places.Length; i++)
                {
                    var distance = _places[i].DistanceTo(at);
                    if (distance >= best) continue;
                    best = distance;
                    hit = i;
                }
                Select(hit);
                if (hit >= 0)
                {
                    _dragging = true;
                    _grab = _places[hit] - at;
                    _dragPartner = Mirror ? PartnerOf(hit) : -1;
                }
                AcceptEvent();
                break;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when !button.Pressed && _dragging:
                _dragging = false;
                Edited?.Invoke();
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when _dragging && Selected >= 0:
                Put(Selected, _dragPartner, ToMetres(motion.Position) + _grab);
                AcceptEvent();
                break;
            case InputEventKey { Pressed: true } key when Selected >= 0:
            {
                var step = Snap > 0 ? Snap : 0.1f;
                var by = key.Keycode switch
                {
                    Key.Left => new Vector2(-step, 0),
                    Key.Right => new Vector2(step, 0),
                    Key.Up => new Vector2(0, step),
                    Key.Down => new Vector2(0, -step),
                    _ => Vector2.Zero,
                };
                if (by == Vector2.Zero) return;
                MoveSelected(_places[Selected] + by);
                AcceptEvent();
                break;
            }
        }
    }

    /// <summary>Puts drone <paramref name="index"/> at <paramref name="place"/> (snapped), and <paramref name="partner"/> at its mirror image.</summary>
    private void Put(int index, int partner, Vector2 place, bool snap = true)
    {
        if (snap && Snap > 0) place = place.Snapped(new Vector2(Snap, Snap));
        _places[index] = place;
        if (partner >= 0) _places[partner] = new Vector2(-place.X, place.Y);
        SelectionChanged?.Invoke();
        QueueRedraw();
    }

    /// <summary>The drone mirroring <paramref name="index"/> across the centre line, if any (not for one on the line).</summary>
    private int PartnerOf(int index)
    {
        var place = _places[index];
        if (Mathf.Abs(place.X) < 0.05f) return -1;
        var mirror = new Vector2(-place.X, place.Y);
        for (var i = 0; i < _places.Length; i++)
            if (i != index && _places[i].DistanceTo(mirror) < 0.3f) return i;
        return -1;
    }
}
