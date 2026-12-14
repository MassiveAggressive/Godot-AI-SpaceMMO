using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// The formation editor's drawing board: a top view in metres (X to the right, Y forward, the ship's nose up) with
/// a 1 m grid, the ship's outline and centre, and the drones as numbered discs. Drag a drone to move it: it is
/// pulled onto the lines it shares with other drones and the ship's centre (same X, same Y, or the line through two
/// of them; <see cref="Align"/>), shown as glowing guides, otherwise snapped to <see cref="Snap"/>. With a
/// <see cref="Reference"/> (right click a drone or the centre) and an angle or distance step, the drone moves in
/// those steps around the reference instead. Alt held moves freely. With <see cref="Mirror"/> its mirror image on
/// the other side follows. Arrow keys nudge the selected drone; Shift+arrows turn it around the reference
/// (left/right) or move it nearer/farther (down/up). The wheel zooms. Reports each finished change with
/// <see cref="Edited"/>.
/// </summary>
[GlobalClass]
public partial class FormationCanvas : Control
{
    public const int NoReference = -2;
    public const int CentreReference = -1;

    private const float MinReach = 5f;
    private const float MaxReach = 32f;
    private const float DroneRadius = 1.1f;
    /// <summary>Screen pixels within which a dragged drone is pulled onto a guide.</summary>
    private const float PullPixels = 10f;
    /// <summary>The showroom's goliath_solace, the ship the distances are made for: 6 m wide, 7.9 m long.</summary>
    private static readonly Vector2 ShipSize = new(6f, 7.9f);

    private static readonly Color Back = new(0.05f, 0.06f, 0.09f);
    private static readonly Color Minor = new(1f, 1f, 1f, 0.06f);
    private static readonly Color Major = new(1f, 1f, 1f, 0.16f);
    private static readonly Color Axis = new(0.4f, 0.75f, 1f, 0.35f);
    private static readonly Color Ship = new(0.6f, 0.68f, 0.8f);
    private static readonly Color Centre = new(1f, 0.95f, 0.55f);
    private static readonly Color Drone = new(1f, 0.72f, 0.3f);
    private static readonly Color Picked = new(0.45f, 0.95f, 1f);
    private static readonly Color Guide = new(1f, 0.35f, 0.85f);
    private static readonly Color ReferenceColor = new(0.45f, 1f, 0.55f);
    private static readonly Color TextBack = new(0f, 0f, 0f, 0.7f);

    private Vector2[] _places = [];
    private int _dragPartner = -1;
    private Vector2 _grab;
    private bool _dragging;
    private float _reach = 16f;
    private int _reference = NoReference;
    /// <summary>1 right after the dragged drone lines up with something new, fading to 0 (the "lined up" flash).</summary>
    private float _flash;
    /// <summary>What the selected drone is lined up with now, to flash only when that changes.</summary>
    private string _alignedWith = "";

    /// <summary>The drones' places in metres; set to show another layout.</summary>
    public Vector2[] Places
    {
        get => _places;
        set
        {
            _places = value;
            Selected = Math.Min(Selected, _places.Length - 1);
            if (_reference >= _places.Length) Reference = NoReference;
            QueueRedraw();
        }
    }

    public int Selected { get; private set; } = -1;
    /// <summary>Grid step (m) drones snap to when moved; 0 moves them freely.</summary>
    public float Snap { get; set; } = 0.25f;
    public bool Mirror { get; set; } = true;
    /// <summary>Whether a dragged drone is pulled onto the lines it shares with other drones and the ship's centre.</summary>
    public bool Align { get; set; } = true;
    /// <summary>Angle step (degrees) around the reference; 0 leaves the angle free.</summary>
    public float AngleStep { get; set; } = 15f;
    /// <summary>Distance step (m) from the reference; 0 leaves the distance free.</summary>
    public float DistanceStep { get; set; } = 0.5f;

    /// <summary>The drone angles and distances are measured from, <see cref="CentreReference"/> or <see cref="NoReference"/>.</summary>
    public int Reference
    {
        get => _reference;
        set
        {
            _reference = value;
            ReferenceChanged?.Invoke();
            QueueRedraw();
        }
    }

    /// <summary>Where the selected drone's angle and distance are measured from, if it has a reference other than itself (or its mirror twin).</summary>
    public Vector2? ReferencePoint => Selected < 0 ? null : ReferenceFor(Selected, CurrentPartner());

    /// <summary>A drone was moved (drag finished, or a nudge).</summary>
    public event Action? Edited;
    /// <summary>The selection or the selected drone's place changed (also while dragging).</summary>
    public event Action? SelectionChanged;
    public event Action? ReferenceChanged;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        ClipContents = true;
        Resized += QueueRedraw;
    }

    public override void _Process(double delta)
    {
        if (_flash <= 0) return;
        _flash = Mathf.Max(0f, _flash - (float)delta * 2.5f);
        QueueRedraw();
    }

    /// <summary>
    /// Moves the selected drone to <paramref name="place"/> (its mirror image follows when mirroring), snapped to the
    /// grid unless <paramref name="snap"/> is false (typed coordinates stay as typed).
    /// </summary>
    public void MoveSelected(Vector2 place, bool snap = true)
    {
        if (Selected < 0) return;
        if (snap && Snap > 0) place = place.Snapped(new Vector2(Snap, Snap));
        Put(Selected, Mirror ? PartnerOf(Selected) : -1, place);
        Edited?.Invoke();
    }

    public void Select(int index)
    {
        Selected = index;
        _alignedWith = index >= 0 ? AlignedWith(index, CurrentPartner()) : "";
        SelectionChanged?.Invoke();
        QueueRedraw();
    }

    private float Scale => Mathf.Min(Size.X, Size.Y) / (2f * _reach);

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
        var font = GetThemeDefaultFont();
        DrawGrid(font);
        DrawShip(font);

        var partner = Selected >= 0 ? CurrentPartner() : -1;
        if (Selected >= 0) DrawGuides(FormationGuides.Find(_places[Selected], Anchors(Selected, partner)));
        if (Selected >= 0 && ReferenceFor(Selected, partner) is { } origin) DrawMeasure(font, origin, _places[Selected]);
        DrawReference(font);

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

        if (Selected < 0) return;
        var selected = ToScreen(_places[Selected]);
        if (_flash > 0)
            DrawArc(selected, DroneRadius * Scale + 4f + (1f - _flash) * 24f, 0, Mathf.Tau, 48, Guide with { A = _flash }, 3f);
        var place = _places[Selected];
        Tag(font, selected + new Vector2(0, DroneRadius * Scale + 16f), $"X {place.X:0.00}   Y {place.Y:0.00}", Colors.White);
    }

    private void DrawGrid(Font font)
    {
        var half = Size / 2f / Scale; // metres from the centre to each edge
        for (var m = -Mathf.Ceil(half.X); m <= half.X; m++)
        {
            DrawLine(ToScreen(new Vector2(m, -half.Y)), ToScreen(new Vector2(m, half.Y)), m == 0 ? Axis : (int)m % 5 == 0 ? Major : Minor);
            if (m != 0 && (int)m % 5 == 0)
                DrawString(font, ToScreen(new Vector2(m, 0)) + new Vector2(3f, 14f), $"{m}", HorizontalAlignment.Left, -1, 11, Major with { A = 0.5f });
        }
        for (var m = -Mathf.Ceil(half.Y); m <= half.Y; m++)
        {
            DrawLine(ToScreen(new Vector2(-half.X, m)), ToScreen(new Vector2(half.X, m)), m == 0 ? Axis : (int)m % 5 == 0 ? Major : Minor);
            if (m != 0 && (int)m % 5 == 0)
                DrawString(font, ToScreen(new Vector2(0, m)) + new Vector2(4f, -3f), $"{m}", HorizontalAlignment.Left, -1, 11, Major with { A = 0.5f });
        }
    }

    /// <summary>The ship: its outline, an arrow to the nose, and a clear mark on its centre (0, 0).</summary>
    private void DrawShip(Font font)
    {
        var corner = ToScreen(new Vector2(-ShipSize.X / 2f, ShipSize.Y / 2f));
        DrawRect(new Rect2(corner, ShipSize * Scale), Ship with { A = 0.12f });
        DrawRect(new Rect2(corner, ShipSize * Scale), Ship, false, 2f);
        DrawColoredPolygon(
        [
            ToScreen(new Vector2(0f, ShipSize.Y / 2f - 0.3f)),
            ToScreen(new Vector2(1.4f, ShipSize.Y / 2f - 2.6f)),
            ToScreen(new Vector2(-1.4f, ShipSize.Y / 2f - 2.6f)),
        ], Ship with { A = 0.6f });

        var centre = ToScreen(Vector2.Zero);
        var across = ShipSize.X / 2f + 1.2f;
        var along = ShipSize.Y / 2f + 1.2f;
        DrawLine(ToScreen(new Vector2(-across, 0)), ToScreen(new Vector2(across, 0)), Centre with { A = 0.7f }, 1.5f);
        DrawLine(ToScreen(new Vector2(0, -along)), ToScreen(new Vector2(0, along)), Centre with { A = 0.7f }, 1.5f);
        DrawCircle(centre, 4f, Centre);
        DrawArc(centre, 9f, 0, Mathf.Tau, 32, Centre, 1.5f);
        DrawString(font, centre + new Vector2(11f, -9f), "Merkez", HorizontalAlignment.Left, -1, 12, Centre);
    }

    /// <summary>The lines the selected drone is on, glowing (more right after it lines up), with rings on the anchors.</summary>
    private void DrawGuides(List<FormationGuide> guides)
    {
        foreach (var guide in guides)
        {
            var direction = (guide.To - guide.From).Normalized();
            var from = ToScreen(guide.From - direction * 1.5f);
            var to = ToScreen(guide.To + direction * 1.5f);
            DrawLine(from, to, Guide with { A = 0.18f + 0.4f * _flash }, 8f);
            DrawLine(from, to, Guide, 2f);
            foreach (var anchor in guide.Anchors)
                DrawArc(ToScreen(anchor), anchor == Vector2.Zero ? 13f : DroneRadius * Scale + 5f, 0, Mathf.Tau, 32, Guide, 2f);
        }
    }

    /// <summary>The selected drone's angle and distance from the reference: a line, a circle with step ticks, and an arc from straight ahead.</summary>
    private void DrawMeasure(Font font, Vector2 origin, Vector2 place)
    {
        var offset = place - origin;
        var distance = offset.Length();
        if (distance < 0.01f) return;
        var angle = FormationGuides.Compass(offset);
        var centre = ToScreen(origin);
        var radius = distance * Scale;

        DrawArc(centre, radius, 0, Mathf.Tau, 96, ReferenceColor with { A = 0.22f }, 1f);
        if (AngleStep > 0 && radius > 24f)
            for (var a = 0f; a < 360f; a += AngleStep)
            {
                var tick = (int)a % 45 == 0 ? 0.45f : 0.2f;
                DrawLine(ToScreen(origin + FormationGuides.Direction(a) * (distance - tick)),
                    ToScreen(origin + FormationGuides.Direction(a) * (distance + tick)), ReferenceColor with { A = 0.45f }, 1f);
            }
        DrawDashedLine(centre, ToScreen(origin + new Vector2(0, distance)), ReferenceColor with { A = 0.5f }, 1f, 4f);
        DrawLine(centre, ToScreen(place), ReferenceColor, 2f);

        // Screen angles run clockwise from the screen's right; compass 0° is up, so screen = compass - 90°.
        var signed = angle > 180f ? angle - 360f : angle;
        var arc = Mathf.Min(radius * 0.4f, 46f);
        if (arc > 6f)
            DrawArc(centre, arc, Mathf.DegToRad(-90f), Mathf.DegToRad(signed - 90f), 48, ReferenceColor, 2f);

        var middle = (centre + ToScreen(place)) / 2f;
        Tag(font, middle + new Vector2(0, -14f), $"{angle:0.#}°  ·  {distance:0.00} m", ReferenceColor);
    }

    private void DrawReference(Font font)
    {
        if (_reference == CentreReference)
        {
            DrawArc(ToScreen(Vector2.Zero), 17f, 0, Mathf.Tau, 32, ReferenceColor, 2.5f);
            return;
        }
        if (_reference < 0 || _reference >= _places.Length) return;
        var at = ToScreen(_places[_reference]);
        DrawArc(at, DroneRadius * Scale + 8f, 0, Mathf.Tau, 32, ReferenceColor, 2.5f);
        DrawString(font, at + new Vector2(DroneRadius * Scale + 8f, -DroneRadius * Scale - 2f), "R",
            HorizontalAlignment.Left, -1, 13, ReferenceColor);
    }

    /// <summary>A small label centred on <paramref name="at"/> on a dark backing.</summary>
    private void Tag(Font font, Vector2 at, string text, Color color)
    {
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 12);
        DrawRect(new Rect2(at - new Vector2(size.X / 2f + 4f, 12f), size + new Vector2(8f, 4f)), TextBack);
        DrawString(font, at + new Vector2(-size.X / 2f, 0f), text, HorizontalAlignment.Left, -1, 12, color);
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when button.Pressed:
            {
                GrabFocus();
                var at = ToMetres(button.Position);
                var hit = DroneAt(at);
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
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } button:
            {
                var at = ToMetres(button.Position);
                var hit = DroneAt(at);
                Reference = hit >= 0 ? hit : at.Length() < 1.5f ? CentreReference : NoReference;
                AcceptEvent();
                break;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel:
                _reach = Mathf.Clamp(_reach * (wheel.ButtonIndex == MouseButton.WheelUp ? 0.9f : 1f / 0.9f), MinReach, MaxReach);
                QueueRedraw();
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when _dragging && Selected >= 0:
                Put(Selected, _dragPartner, Place(ToMetres(motion.Position) + _grab, motion.AltPressed));
                AcceptEvent();
                break;
            case InputEventKey { Pressed: true } key when Selected >= 0:
                if (key.ShiftPressed ? NudgeAround(key.Keycode) : Nudge(key.Keycode)) AcceptEvent();
                break;
        }
    }

    private bool Nudge(Key key)
    {
        var step = Snap > 0 ? Snap : 0.1f;
        var by = key switch
        {
            Key.Left => new Vector2(-step, 0),
            Key.Right => new Vector2(step, 0),
            Key.Up => new Vector2(0, step),
            Key.Down => new Vector2(0, -step),
            _ => Vector2.Zero,
        };
        if (by == Vector2.Zero) return false;
        MoveSelected(_places[Selected] + by);
        return true;
    }

    /// <summary>Turns the selected drone around the reference (left/right) or moves it nearer/farther (down/up), one step.</summary>
    private bool NudgeAround(Key key)
    {
        if (ReferencePoint is not { } origin) return false;
        var offset = _places[Selected] - origin;
        var angle = FormationGuides.Compass(offset);
        var distance = offset.Length();
        var turn = AngleStep > 0 ? AngleStep : 5f;
        var step = DistanceStep > 0 ? DistanceStep : 0.25f;
        switch (key)
        {
            case Key.Left: angle -= turn; break;
            case Key.Right: angle += turn; break;
            case Key.Up: distance += step; break;
            case Key.Down: distance = Mathf.Max(step, distance - step); break;
            default: return false;
        }
        MoveSelected(origin + FormationGuides.Direction(angle) * distance, snap: false);
        return true;
    }

    /// <summary>Where a dragged drone goes for the pointer at <paramref name="raw"/>: in steps around the reference, or onto guides and the grid.</summary>
    private Vector2 Place(Vector2 raw, bool free)
    {
        if (free) return raw;
        if (ReferenceFor(Selected, _dragPartner) is { } origin && (AngleStep > 0 || DistanceStep > 0))
            return FormationGuides.Polar(raw, origin, AngleStep, DistanceStep);
        var (place, lockedX, lockedY) = Align
            ? FormationGuides.Snap(raw, Anchors(Selected, _dragPartner), PullPixels / Scale)
            : (raw, false, false);
        if (Snap > 0)
        {
            if (!lockedX) place.X = Mathf.Snapped(place.X, Snap);
            if (!lockedY) place.Y = Mathf.Snapped(place.Y, Snap);
        }
        return place;
    }

    /// <summary>Puts drone <paramref name="index"/> at <paramref name="place"/>, and <paramref name="partner"/> at its mirror image.</summary>
    private void Put(int index, int partner, Vector2 place)
    {
        _places[index] = place;
        if (partner >= 0) _places[partner] = new Vector2(-place.X, place.Y);
        var aligned = AlignedWith(index, partner);
        if (aligned.Length > 0 && aligned != _alignedWith) _flash = 1f;
        _alignedWith = aligned;
        SelectionChanged?.Invoke();
        QueueRedraw();
    }

    /// <summary>What drone <paramref name="index"/> lines up with, as text (to notice when it changes).</summary>
    private string AlignedWith(int index, int partner) =>
        string.Join("|", FormationGuides.Find(_places[index], Anchors(index, partner))
            .Select(g => string.Join(";", g.Anchors.Select(a => $"{a.X:0.00},{a.Y:0.00}"))));

    /// <summary>What a drone lines up with: the ship's centre and the other drones, but not its own mirror twin.</summary>
    private List<Vector2> Anchors(int index, int partner)
    {
        var anchors = new List<Vector2> { Vector2.Zero };
        for (var i = 0; i < _places.Length; i++)
            if (i != index && i != partner) anchors.Add(_places[i]);
        return anchors;
    }

    private Vector2? ReferenceFor(int index, int partner) =>
        _reference == CentreReference ? Vector2.Zero
        : _reference >= 0 && _reference < _places.Length && _reference != index && _reference != partner ? _places[_reference]
        : null;

    private int CurrentPartner() => _dragging ? _dragPartner : Mirror ? PartnerOf(Selected) : -1;

    private int DroneAt(Vector2 metres)
    {
        var hit = -1;
        var best = DroneRadius * 1.4f;
        for (var i = 0; i < _places.Length; i++)
        {
            var distance = _places[i].DistanceTo(metres);
            if (distance >= best) continue;
            best = distance;
            hit = i;
        }
        return hit;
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
