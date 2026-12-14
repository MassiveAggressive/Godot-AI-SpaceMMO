using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// The formation editor's drawing board: a top view in metres (X to the right, Y forward, the ship's nose up) with a
/// grid, the ship's outline and centre, and the drones as numbered discs.
/// <para>Selecting: click a drone; Ctrl+click adds or removes one, Shift+click adds; drag a box on empty space (with
/// Ctrl or Shift to add); Ctrl+A all, Esc none. The last one picked is the primary (white ring).</para>
/// <para>Dragging a selected drone does what <see cref="Tool"/> says: moves the selection (the grabbed drone is pulled
/// onto the lines it shares with other drones and the ship's centre, <see cref="Align"/>, else snapped to
/// <see cref="Snap"/>; with a fixed <see cref="Pivot"/> it moves in angle and distance steps around it), turns it
/// around the pivot in <see cref="AngleStep"/>s, or scales it from the pivot in <see cref="ScaleStep"/> percents.
/// Alt held drags freely. With <see cref="Mirror"/> each moved drone's mirror twin follows on the other side.</para>
/// <para>The pivot is the selection's centre, the ship's centre, a drone, or a free point (right click: on a drone,
/// the centre, or empty space; the free point can be dragged). Keys: arrows move the selection (the view when
/// nothing is selected), Shift+left/right turn it, Shift+up/down scale it (or, for one drone with a fixed pivot,
/// move it farther/nearer); G/R/S pick the tool; Home resets the view. The wheel zooms at the pointer, Shift+wheel
/// moves the view up and down, the middle button (or Space+left) drags it.</para>
/// Reports each finished change with <see cref="Edited"/>.
/// </summary>
[GlobalClass]
public partial class FormationCanvas : Control
{
    public const int SelectionPivot = -2;
    public const int CentrePivot = -1;
    public const int PointPivot = -3;

    private const float DefaultReach = 16f;
    private const float MinReach = 1f;
    private const float MaxReach = 1000f;
    private const float DroneRadius = 1.1f;
    /// <summary>Screen pixels within which a dragged drone is pulled onto a guide.</summary>
    private const float PullPixels = 10f;
    /// <summary>Screen pixels the pointer moves before a press becomes a drag.</summary>
    private const float DragPixels = 4f;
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
    private static readonly Color PivotColor = new(0.45f, 1f, 0.55f);
    private static readonly Color TextBack = new(0f, 0f, 0f, 0.7f);

    private Vector2[] _places = [];
    private readonly List<int> _selection = new();
    private float _reach = DefaultReach;
    /// <summary>The point (metres) at the board's centre.</summary>
    private Vector2 _view;
    private int _pivot = SelectionPivot;
    private Vector2 _point;
    private FormationTool _tool;
    /// <summary>1 right after the dragged drone lines up with something new, fading to 0 (the "lined up" flash).</summary>
    private float _flash;
    /// <summary>What the primary drone is lined up with now, to flash only when that changes.</summary>
    private string _alignedWith = "";

    // The drag going on.
    private CanvasDrag _drag;
    private Vector2 _pressAt;
    private Vector2 _pressMetres;
    private Vector2 _pointer;
    private bool _additive;
    private bool _moved;
    private int _pressedDrone = -1;
    private Vector2 _grab;
    private string _dragLabel = "";
    /// <summary>The axis a drag is locked to (X or Y pressed while dragging), or zero when free.</summary>
    private Vector2 _axis;
    /// <summary>Whether Alt was held at the last pointer move (to redo the drag when the axis changes).</summary>
    private bool _free;
    // The selection's transform going on: where everything started, what moves, and the pivot.
    private Vector2[] _start = [];
    private int[] _moving = [];
    private (int Drone, int Partner)[] _partners = [];
    private HashSet<int> _movingSet = new();
    private Vector2 _transformPivot;

    /// <summary>The drones' places in metres; set to show another layout.</summary>
    public Vector2[] Places
    {
        get => _places;
        set
        {
            _places = value;
            _selection.RemoveAll(i => i >= _places.Length);
            _drag = CanvasDrag.None;
            if (_pivot >= _places.Length) Pivot = SelectionPivot;
            SelectionChanged?.Invoke();
            QueueRedraw();
        }
    }

    /// <summary>The primary selected drone (the last one picked), or -1.</summary>
    public int Selected => _selection.Count > 0 ? _selection[^1] : -1;
    public IReadOnlyList<int> Selection => _selection;

    /// <summary>Grid step (m) drones snap to when moved; 0 moves them freely.</summary>
    public float Snap { get; set; } = 0.25f;
    public bool Mirror { get; set; } = true;
    /// <summary>Whether a dragged drone is pulled onto the lines it shares with other drones and the ship's centre.</summary>
    public bool Align { get; set; } = true;
    /// <summary>Angle step (degrees) for turning and for moving around a fixed pivot; 0 leaves angles free.</summary>
    public float AngleStep { get; set; } = 15f;
    /// <summary>Distance step (m) from a fixed pivot when moving; 0 leaves the distance free.</summary>
    public float DistanceStep { get; set; } = 0.5f;
    /// <summary>Scale step in percent when scaling; 0 scales freely.</summary>
    public float ScaleStep { get; set; } = 5f;

    public FormationTool Tool
    {
        get => _tool;
        set
        {
            _tool = value;
            ToolChanged?.Invoke();
            QueueRedraw();
        }
    }

    /// <summary>What the selection turns and scales around: <see cref="SelectionPivot"/>, <see cref="CentrePivot"/>, <see cref="PointPivot"/> or a drone.</summary>
    public int Pivot
    {
        get => _pivot;
        set
        {
            _pivot = value;
            PivotChanged?.Invoke();
            QueueRedraw();
        }
    }

    /// <summary>The free pivot point (metres), used when <see cref="Pivot"/> is <see cref="PointPivot"/>.</summary>
    public Vector2 PivotPoint
    {
        get => _point;
        set
        {
            _point = value;
            PivotChanged?.Invoke();
            QueueRedraw();
        }
    }

    /// <summary>
    /// Where the primary drone's angle and distance are measured from: a fixed pivot (not the selection's centre, and
    /// not a drone that moves with the selection), when exactly one drone is selected.
    /// </summary>
    public Vector2? ReferencePoint => _selection.Count == 1 ? FixedPivot(MovingSet()) : null;

    /// <summary>The drones were moved (drag finished, a nudge, or a typed change).</summary>
    public event Action? Edited;
    /// <summary>The selection or the selected drones' places changed (also while dragging).</summary>
    public event Action? SelectionChanged;
    public event Action? PivotChanged;
    public event Action? ToolChanged;
    /// <summary>The view was zoomed or moved.</summary>
    public event Action? ViewChanged;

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

    // ---- Selection and transforms (also used by the editor's typed values) ----

    public void SelectOnly(int index)
    {
        _selection.Clear();
        if (index >= 0 && index < _places.Length) _selection.Add(index);
        OnSelectionChanged();
    }

    public void SelectAll()
    {
        _selection.Clear();
        _selection.AddRange(Enumerable.Range(0, _places.Length));
        OnSelectionChanged();
    }

    /// <summary>Moves the selected drones by <paramref name="by"/> metres.</summary>
    public void MoveSelectionBy(Vector2 by) => Transform(place => place + by);

    /// <summary>Moves the selected drones so the primary one lands on <paramref name="place"/>.</summary>
    public void MovePrimaryTo(Vector2 place)
    {
        if (Selected >= 0) MoveSelectionBy(place - _places[Selected]);
    }

    /// <summary>Turns the selected drones clockwise by <paramref name="degrees"/> around the pivot.</summary>
    public void TurnSelection(float degrees)
    {
        var pivot = PivotOf();
        Transform(place => pivot + FormationGuides.Turn(place - pivot, degrees));
    }

    /// <summary>Scales the selected drones' distances from the pivot by <paramref name="factor"/>.</summary>
    public void ScaleSelection(float factor)
    {
        var pivot = PivotOf();
        Transform(place => pivot + (place - pivot) * factor);
    }

    public void ResetView()
    {
        _view = Vector2.Zero;
        _reach = DefaultReach;
        ViewChanged?.Invoke();
        QueueRedraw();
    }

    /// <summary>Zooms in (factor below 1) or out around the board's centre.</summary>
    public void ZoomBy(float factor)
    {
        _reach = Mathf.Clamp(_reach * factor, MinReach, MaxReach);
        ViewChanged?.Invoke();
        QueueRedraw();
    }

    /// <summary>How many metres the board shows across its shorter side.</summary>
    public float ViewSize => _reach * 2f;

    private void Transform(Func<Vector2, Vector2> change)
    {
        if (_selection.Count == 0) return;
        Begin();
        Apply(change);
        Edited?.Invoke();
    }

    /// <summary>Starts a change of the selection: remembers where everything is, what moves, and the pivot.</summary>
    private void Begin()
    {
        _start = (Vector2[])_places.Clone();
        _moving = _selection.ToArray();
        _partners = Mirror
            ? _moving.Select(i => (Drone: i, Partner: PartnerOf(i))).Where(p => p.Partner >= 0 && !_selection.Contains(p.Partner)).ToArray()
            : [];
        _movingSet = MovingSet(_moving, _partners);
        _transformPivot = PivotOf();
    }

    /// <summary>Puts each moving drone at <paramref name="change"/> of where it started, and its mirror twin across.</summary>
    private void Apply(Func<Vector2, Vector2> change)
    {
        foreach (var i in _moving) _places[i] = change(_start[i]);
        foreach (var (drone, partner) in _partners) _places[partner] = new Vector2(-_places[drone].X, _places[drone].Y);
        var aligned = AlignedWith(Selected, _movingSet);
        if (aligned.Length > 0 && aligned != _alignedWith) _flash = 1f;
        _alignedWith = aligned;
        SelectionChanged?.Invoke();
        QueueRedraw();
    }

    private void OnSelectionChanged()
    {
        _alignedWith = Selected >= 0 ? AlignedWith(Selected, MovingSet()) : "";
        SelectionChanged?.Invoke();
        QueueRedraw();
    }

    // ---- Pivot ----

    /// <summary>The pivot as a point: fixed ones where they are, else the centre of the selection.</summary>
    private Vector2 PivotOf() => _pivot switch
    {
        CentrePivot => Vector2.Zero,
        PointPivot => _point,
        >= 0 when _pivot < _places.Length => _places[_pivot],
        _ => SelectionCentre(),
    };

    /// <summary>The pivot if it stays put while <paramref name="moving"/> move (so places can be measured from it).</summary>
    private Vector2? FixedPivot(HashSet<int> moving) => _pivot switch
    {
        CentrePivot => Vector2.Zero,
        PointPivot => _point,
        >= 0 when _pivot < _places.Length && !moving.Contains(_pivot) => _places[_pivot],
        _ => null,
    };

    private Vector2 SelectionCentre()
    {
        if (_selection.Count == 0) return Vector2.Zero;
        var min = _places[_selection[0]];
        var max = min;
        foreach (var i in _selection)
        {
            min = min.Min(_places[i]);
            max = max.Max(_places[i]);
        }
        return (min + max) / 2f;
    }

    // ---- View ----

    private float Scale => Mathf.Min(Size.X, Size.Y) / (2f * _reach);

    private Vector2 ToScreen(Vector2 metres) => Size / 2f + new Vector2(metres.X - _view.X, _view.Y - metres.Y) * Scale;

    private Vector2 ToMetres(Vector2 screen)
    {
        var local = (screen - Size / 2f) / Scale;
        return _view + new Vector2(local.X, -local.Y);
    }

    // ---- Drawing ----

    public override void _Draw()
    {
        if (Size.X < 10 || Size.Y < 10) return; // not laid out yet
        DrawRect(new Rect2(Vector2.Zero, Size), Back);
        var font = GetThemeDefaultFont();
        DrawGrid(font);
        DrawShip();

        var moving = _drag == CanvasDrag.Drones ? _movingSet : MovingSet();
        if (Selected >= 0) DrawGuides(FormationGuides.Find(_places[Selected], Anchors(moving)));
        if (_selection.Count == 1 && FixedPivot(moving) is { } origin) DrawMeasure(font, origin, _places[Selected]);
        DrawSelectionBox();

        if (_drag == CanvasDrag.Drones && _axis != Vector2.Zero && Selected >= 0) DrawAxis(font);

        for (var i = 0; i < _places.Length; i++)
        {
            var at = ToScreen(_places[i]);
            var color = _selection.Contains(i) ? Picked : Drone;
            DrawCircle(at, DroneRadius * Scale, color with { A = 0.85f });
            if (i == Selected) DrawArc(at, DroneRadius * Scale + 3f, 0, Mathf.Tau, 32, Colors.White, 2f);
            var label = (i + 1).ToString();
            var size = font.GetStringSize(label, HorizontalAlignment.Left, -1, 14);
            DrawString(font, at + new Vector2(-size.X / 2f, 5f), label, HorizontalAlignment.Left, -1, 14, Colors.Black);
        }

        DrawPivot(font);
        if (_drag == CanvasDrag.Drones && _moved && _tool != FormationTool.Move)
        {
            DrawDashedLine(ToScreen(_transformPivot), _pointer, PivotColor, 1.5f, 5f);
            Tag(font, _pointer + new Vector2(0, -18f), _dragLabel, PivotColor);
        }
        if (_drag == CanvasDrag.Box && _moved)
        {
            var box = new Rect2(_pressAt, _pointer - _pressAt).Abs();
            DrawRect(box, Picked with { A = 0.1f });
            DrawRect(box, Picked, false, 1f);
        }

        if (Selected >= 0)
        {
            var selected = ToScreen(_places[Selected]);
            if (_flash > 0)
                DrawArc(selected, DroneRadius * Scale + 4f + (1f - _flash) * 24f, 0, Mathf.Tau, 48, Guide with { A = _flash }, 3f);
            var place = _places[Selected];
            Tag(font, selected + new Vector2(0, DroneRadius * Scale + 16f), $"X {place.X:0.00}   Y {place.Y:0.00}", Colors.White);
        }

    }

    private void DrawGrid(Font font)
    {
        var low = ToMetres(new Vector2(0, Size.Y));
        var high = ToMetres(new Vector2(Size.X, 0));
        var step = 1f;
        foreach (var candidate in new[] { 1f, 5f, 10f, 50f, 100f, 500f, 1000f })
        {
            step = candidate;
            if (candidate * Scale >= 8f) break;
        }
        var major = step * 5f;
        var origin = ToScreen(Vector2.Zero);
        var labelY = Mathf.Clamp(origin.Y + 14f, 14f, Size.Y - 4f);
        var labelX = Mathf.Clamp(origin.X + 4f, 4f, Size.X - 34f);
        for (var m = Mathf.Floor(low.X / step) * step; m <= high.X; m += step)
        {
            var isMajor = Mathf.IsZeroApprox(Mathf.PosMod(m, major));
            DrawLine(ToScreen(new Vector2(m, low.Y)), ToScreen(new Vector2(m, high.Y)),
                Mathf.IsZeroApprox(m) ? Axis : isMajor ? Major : Minor);
            if (isMajor && !Mathf.IsZeroApprox(m))
                DrawString(font, new Vector2(ToScreen(new Vector2(m, 0)).X + 3f, labelY), $"{m:0.#}",
                    HorizontalAlignment.Left, -1, 11, Major with { A = 0.5f });
        }
        for (var m = Mathf.Floor(low.Y / step) * step; m <= high.Y; m += step)
        {
            var isMajor = Mathf.IsZeroApprox(Mathf.PosMod(m, major));
            DrawLine(ToScreen(new Vector2(low.X, m)), ToScreen(new Vector2(high.X, m)),
                Mathf.IsZeroApprox(m) ? Axis : isMajor ? Major : Minor);
            if (isMajor && !Mathf.IsZeroApprox(m))
                DrawString(font, new Vector2(labelX, ToScreen(new Vector2(0, m)).Y - 3f), $"{m:0.#}",
                    HorizontalAlignment.Left, -1, 11, Major with { A = 0.5f });
        }
    }

    /// <summary>The axis a drag is locked to: a long line through where the grabbed drone started, X red, Y green.</summary>
    private void DrawAxis(Font font)
    {
        var isX = _axis.X != 0;
        var colour = isX ? new Color(1f, 0.38f, 0.38f) : new Color(0.55f, 0.95f, 0.4f);
        var through = _start[Selected];
        var far = _reach * 4f + _view.Length() + through.Length();
        DrawLine(ToScreen(through - _axis * far), ToScreen(through + _axis * far), colour with { A = 0.25f }, 6f);
        DrawLine(ToScreen(through - _axis * far), ToScreen(through + _axis * far), colour, 1.5f);
        Tag(font, _pointer + new Vector2(0, 30f), isX ? "X ekseni (X: kaldır)" : "Y ekseni (Y: kaldır)", colour);
    }

    /// <summary>The ship: its outline, an arrow to the nose, and a clear mark on its centre (0, 0).</summary>
    private void DrawShip()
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
        DrawString(GetThemeDefaultFont(), centre + new Vector2(11f, -9f), "Merkez", HorizontalAlignment.Left, -1, 12, Centre);
    }

    /// <summary>The lines the primary drone is on, glowing (more right after it lines up), with rings on the anchors.</summary>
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
                DrawArc(ToScreen(anchor), IsDroneAt(anchor) ? DroneRadius * Scale + 5f : 13f, 0, Mathf.Tau, 32, Guide, 2f);
        }
    }

    /// <summary>The primary drone's angle and distance from a fixed pivot: a line, a circle with step ticks, and an arc from straight ahead.</summary>
    private void DrawMeasure(Font font, Vector2 origin, Vector2 place)
    {
        var offset = place - origin;
        var distance = offset.Length();
        if (distance < 0.01f) return;
        var angle = FormationGuides.Compass(offset);
        var centre = ToScreen(origin);
        var radius = distance * Scale;

        DrawArc(centre, radius, 0, Mathf.Tau, 96, PivotColor with { A = 0.22f }, 1f);
        if (AngleStep > 0 && radius > 24f && 360f / AngleStep <= 720f)
            for (var a = 0f; a < 360f; a += AngleStep)
            {
                var tick = Mathf.IsZeroApprox(Mathf.PosMod(a, 45f)) ? 0.45f : 0.2f;
                DrawLine(ToScreen(origin + FormationGuides.Direction(a) * (distance - tick)),
                    ToScreen(origin + FormationGuides.Direction(a) * (distance + tick)), PivotColor with { A = 0.45f }, 1f);
            }
        DrawDashedLine(centre, ToScreen(origin + new Vector2(0, distance)), PivotColor with { A = 0.5f }, 1f, 4f);
        DrawLine(centre, ToScreen(place), PivotColor, 2f);

        // Screen angles run clockwise from the screen's right; compass 0° is up, so screen = compass - 90°.
        var signed = angle > 180f ? angle - 360f : angle;
        var arc = Mathf.Min(radius * 0.4f, 46f);
        if (arc > 6f)
            DrawArc(centre, arc, Mathf.DegToRad(-90f), Mathf.DegToRad(signed - 90f), 48, PivotColor, 2f);

        var middle = (centre + ToScreen(place)) / 2f;
        Tag(font, middle + new Vector2(0, -14f), $"{angle:0.#}°  ·  {distance:0.00} m", PivotColor);
    }

    /// <summary>A dashed box around two or more selected drones.</summary>
    private void DrawSelectionBox()
    {
        if (_selection.Count < 2) return;
        var min = _places[_selection[0]];
        var max = min;
        foreach (var i in _selection)
        {
            min = min.Min(_places[i]);
            max = max.Max(_places[i]);
        }
        var pad = new Vector2(DroneRadius + 0.5f, -(DroneRadius + 0.5f)) * Scale;
        var a = ToScreen(new Vector2(min.X, max.Y)) - pad;
        var b = ToScreen(new Vector2(max.X, min.Y)) + pad;
        var colour = Picked with { A = 0.45f };
        DrawDashedLine(a, new Vector2(b.X, a.Y), colour, 1f, 5f);
        DrawDashedLine(new Vector2(b.X, a.Y), b, colour, 1f, 5f);
        DrawDashedLine(b, new Vector2(a.X, b.Y), colour, 1f, 5f);
        DrawDashedLine(new Vector2(a.X, b.Y), a, colour, 1f, 5f);
    }

    private void DrawPivot(Font font)
    {
        switch (_pivot)
        {
            case CentrePivot:
                DrawArc(ToScreen(Vector2.Zero), 17f, 0, Mathf.Tau, 32, PivotColor, 2.5f);
                break;
            case PointPivot:
            {
                var at = ToScreen(_point);
                DrawColoredPolygon([at + new Vector2(0, -8), at + new Vector2(8, 0), at + new Vector2(0, 8), at + new Vector2(-8, 0)],
                    PivotColor with { A = 0.35f });
                DrawPolyline([at + new Vector2(0, -8), at + new Vector2(8, 0), at + new Vector2(0, 8), at + new Vector2(-8, 0), at + new Vector2(0, -8)],
                    PivotColor, 2f);
                DrawString(font, at + new Vector2(11f, -6f), "Pivot", HorizontalAlignment.Left, -1, 12, PivotColor);
                break;
            }
            case >= 0 when _pivot < _places.Length:
            {
                var at = ToScreen(_places[_pivot]);
                DrawArc(at, DroneRadius * Scale + 8f, 0, Mathf.Tau, 32, PivotColor, 2.5f);
                DrawString(font, at + new Vector2(DroneRadius * Scale + 8f, -DroneRadius * Scale - 2f), "P",
                    HorizontalAlignment.Left, -1, 13, PivotColor);
                break;
            }
            default:
                if (_selection.Count < 2) break;
                var centre = ToScreen(SelectionCentre());
                DrawLine(centre + new Vector2(-7, 0), centre + new Vector2(7, 0), PivotColor, 2f);
                DrawLine(centre + new Vector2(0, -7), centre + new Vector2(0, 7), PivotColor, 2f);
                break;
        }
    }

    /// <summary>A small label centred on <paramref name="at"/> on a dark backing.</summary>
    private void Tag(Font font, Vector2 at, string text, Color color)
    {
        if (text.Length == 0) return;
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 12);
        DrawRect(new Rect2(at - new Vector2(size.X / 2f + 4f, 12f), size + new Vector2(8f, 4f)), TextBack);
        DrawString(font, at + new Vector2(-size.X / 2f, 0f), text, HorizontalAlignment.Left, -1, 12, color);
    }

    // ---- Input ----

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button:
                GrabFocus();
                PressLeft(button);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Middle, Pressed: false } button:
                Release(button);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: true } button:
                GrabFocus();
                _drag = CanvasDrag.Pan;
                _pressAt = button.Position;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } button:
                GrabFocus();
                PressRight(button.Position);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel:
            {
                var up = wheel.ButtonIndex == MouseButton.WheelUp;
                if (wheel.ShiftPressed)
                    _view.Y += (up ? 1f : -1f) * _reach * 0.1f;
                else
                {
                    var before = ToMetres(wheel.Position);
                    _reach = Mathf.Clamp(_reach * (up ? 0.9f : 1f / 0.9f), MinReach, MaxReach);
                    _view += before - ToMetres(wheel.Position);
                }
                ViewChanged?.Invoke();
                QueueRedraw();
                break;
            }
            case InputEventMouseMotion motion:
                Move(motion);
                return; // plain hovering should not swallow anything
            case InputEventKey { Pressed: true } key:
                if (!HandleKey(key)) return;
                break;
            default:
                return;
        }
        AcceptEvent();
    }

    private void PressLeft(InputEventMouseButton button)
    {
        _pressAt = _pointer = button.Position;
        _pressMetres = ToMetres(button.Position);
        _moved = false;
        _pressedDrone = -1;
        _drag = CanvasDrag.None;
        if (Input.IsKeyPressed(Godot.Key.Space))
        {
            _drag = CanvasDrag.Pan;
            return;
        }
        if (_pivot == PointPivot && ToScreen(_point).DistanceTo(button.Position) < 10f)
        {
            _drag = CanvasDrag.Point;
            return;
        }
        var hit = DroneAt(_pressMetres);
        if (hit < 0)
        {
            _drag = CanvasDrag.Box;
            _additive = button.CtrlPressed || button.ShiftPressed;
            return;
        }
        if (button.CtrlPressed)
        {
            if (!_selection.Remove(hit)) _selection.Add(hit);
            OnSelectionChanged();
            return;
        }
        if (!button.ShiftPressed && !_selection.Contains(hit)) _selection.Clear();
        _selection.Remove(hit);
        _selection.Add(hit); // the grabbed drone becomes the primary one
        _pressedDrone = button.ShiftPressed ? -1 : hit;
        OnSelectionChanged();
        Begin();
        _grab = _start[hit] - _pressMetres;
        _dragLabel = "";
        _axis = Vector2.Zero;
        _drag = CanvasDrag.Drones;
    }

    private void Release(InputEventMouseButton button)
    {
        switch (_drag)
        {
            case CanvasDrag.Drones when _moved:
                Edited?.Invoke();
                break;
            case CanvasDrag.Drones when _pressedDrone >= 0 && _selection.Count > 1:
                SelectOnly(_pressedDrone); // a plain click on one of several picks just that one
                break;
            case CanvasDrag.Box:
            {
                if (!_additive) _selection.Clear();
                if (_moved)
                {
                    var box = new Rect2(_pressAt, button.Position - _pressAt).Abs();
                    for (var i = 0; i < _places.Length; i++)
                        if (box.HasPoint(ToScreen(_places[i])) && !_selection.Contains(i)) _selection.Add(i);
                }
                OnSelectionChanged();
                break;
            }
        }
        _drag = CanvasDrag.None;
        QueueRedraw();
    }

    private void PressRight(Vector2 position)
    {
        var at = ToMetres(position);
        var hit = DroneAt(at);
        if (hit >= 0) Pivot = hit == _pivot ? SelectionPivot : hit;
        else if (_pivot == PointPivot && ToScreen(_point).DistanceTo(position) < 10f) Pivot = SelectionPivot;
        else if (ToScreen(Vector2.Zero).DistanceTo(position) < 14f) Pivot = _pivot == CentrePivot ? SelectionPivot : CentrePivot;
        else
        {
            _point = Snap > 0 ? at.Snapped(new Vector2(Snap, Snap)) : at;
            Pivot = PointPivot;
        }
    }

    private void Move(InputEventMouseMotion motion)
    {
        _pointer = motion.Position;
        if (_drag == CanvasDrag.None) return;
        if (!_moved && motion.Position.DistanceTo(_pressAt) < DragPixels && _drag != CanvasDrag.Pan) return;
        _moved = true;
        switch (_drag)
        {
            case CanvasDrag.Pan:
                _view -= new Vector2(motion.Relative.X, -motion.Relative.Y) / Scale;
                break;
            case CanvasDrag.Point:
            {
                var at = ToMetres(motion.Position);
                PivotPoint = motion.AltPressed || Snap <= 0 ? at : at.Snapped(new Vector2(Snap, Snap));
                break;
            }
            case CanvasDrag.Drones:
                _free = motion.AltPressed;
                DragDrones(ToMetres(motion.Position), motion.AltPressed);
                break;
        }
        QueueRedraw();
        AcceptEvent();
    }

    private void DragDrones(Vector2 at, bool free)
    {
        var pivot = _transformPivot;
        switch (_tool)
        {
            case FormationTool.Move:
            {
                var by = Place(at + _grab, free) - _start[Selected];
                if (_axis != Vector2.Zero) by = _axis * by.Dot(_axis);
                Apply(place => place + by);
                break;
            }
            case FormationTool.Rotate:
            {
                var angle = Mathf.Wrap(FormationGuides.Compass(at - pivot) - FormationGuides.Compass(_pressMetres - pivot), -180f, 180f);
                if (!free && AngleStep > 0) angle = Mathf.Snapped(angle, AngleStep);
                Apply(place => pivot + FormationGuides.Turn(place - pivot, angle));
                _dragLabel = $"{angle:0.##}°";
                break;
            }
            case FormationTool.Scale:
            {
                // Locked to an axis, only the distances along it change.
                var axis = _axis;
                var from = axis == Vector2.Zero ? (_pressMetres - pivot).Length() : Mathf.Abs((_pressMetres - pivot).Dot(axis));
                if (from < 0.05f) return;
                var factor = (axis == Vector2.Zero ? (at - pivot).Length() : Mathf.Abs((at - pivot).Dot(axis))) / from;
                if (!free && ScaleStep > 0) factor = Mathf.Max(ScaleStep / 100f, Mathf.Snapped(factor, ScaleStep / 100f));
                Apply(place =>
                {
                    var offset = place - pivot;
                    return axis == Vector2.Zero ? pivot + offset * factor : place + axis * (offset.Dot(axis) * (factor - 1f));
                });
                _dragLabel = $"%{factor * 100f:0.##}";
                break;
            }
        }
    }

    /// <summary>
    /// Keys while dragging drones: X or Y locks the drag to that axis (again: unlocks), Esc puts everything back
    /// where the drag started.
    /// </summary>
    private bool DragKey(InputEventKey key)
    {
        if (key.Echo || key.CtrlPressed) return false;
        switch (key.Keycode)
        {
            case Godot.Key.X:
            case Godot.Key.Y:
                var axis = key.Keycode == Godot.Key.X ? new Vector2(1, 0) : new Vector2(0, 1);
                _axis = _axis == axis ? Vector2.Zero : axis;
                if (_moved) DragDrones(ToMetres(_pointer), _free);
                QueueRedraw();
                return true;
            case Godot.Key.Escape:
                Array.Copy(_start, _places, _places.Length);
                _drag = CanvasDrag.None;
                _moved = false;
                _axis = Vector2.Zero;
                SelectionChanged?.Invoke();
                QueueRedraw();
                return true;
        }
        return false;
    }

    /// <summary>Handles a key; false if it is not one of the board's.</summary>
    private bool HandleKey(InputEventKey key)
    {
        if (_drag == CanvasDrag.Drones && DragKey(key)) return true;
        if (key.CtrlPressed)
        {
            if (key.Keycode != Godot.Key.A) return false;
            SelectAll();
            return true;
        }
        switch (key.Keycode)
        {
            case Godot.Key.G: Tool = FormationTool.Move; return true;
            case Godot.Key.R: Tool = FormationTool.Rotate; return true;
            case Godot.Key.S: Tool = FormationTool.Scale; return true;
            case Godot.Key.Home: ResetView(); return true;
            case Godot.Key.Escape:
                SelectOnly(-1);
                return true;
        }
        var direction = key.Keycode switch
        {
            Godot.Key.Left => new Vector2(-1, 0),
            Godot.Key.Right => new Vector2(1, 0),
            Godot.Key.Up => new Vector2(0, 1),
            Godot.Key.Down => new Vector2(0, -1),
            _ => Vector2.Zero,
        };
        if (direction == Vector2.Zero) return false;
        if (_selection.Count == 0)
        {
            _view += direction * _reach * 0.1f;
            QueueRedraw();
        }
        else if (!key.ShiftPressed) MoveSelectionBy(direction * (Snap > 0 ? Snap : 0.1f));
        else if (direction.X != 0) TurnSelection(direction.X * (AngleStep > 0 ? AngleStep : 5f));
        else if (ReferencePoint is { } origin)
        {
            var offset = _places[Selected] - origin;
            var step = DistanceStep > 0 ? DistanceStep : 0.25f;
            var distance = Mathf.Max(step, offset.Length() + direction.Y * step);
            MovePrimaryTo(origin + FormationGuides.Direction(FormationGuides.Compass(offset)) * distance);
        }
        else ScaleSelection(1f + direction.Y * (ScaleStep > 0 ? ScaleStep : 5f) / 100f);
        return true;
    }

    // ---- Snapping ----

    /// <summary>Where the grabbed drone goes for the pointer at <paramref name="raw"/>: in steps around a fixed pivot, or onto guides and the grid.</summary>
    private Vector2 Place(Vector2 raw, bool free)
    {
        if (free) return raw;
        if (_selection.Count == 1 && FixedPivot(_movingSet) is { } origin && (AngleStep > 0 || DistanceStep > 0))
            return FormationGuides.Polar(raw, origin, AngleStep, DistanceStep);
        var (place, lockedX, lockedY) = Align
            ? FormationGuides.Snap(raw, Anchors(_movingSet), PullPixels / Scale)
            : (raw, false, false);
        if (Snap > 0)
        {
            if (!lockedX) place.X = Mathf.Snapped(place.X, Snap);
            if (!lockedY) place.Y = Mathf.Snapped(place.Y, Snap);
        }
        return place;
    }

    /// <summary>What the primary drone lines up with, as text (to notice when it changes).</summary>
    private string AlignedWith(int index, HashSet<int> moving) =>
        index < 0 ? "" : string.Join("|", FormationGuides.Find(_places[index], Anchors(moving))
            .Select(g => string.Join(";", g.Anchors.Select(a => $"{a.X:0.00},{a.Y:0.00}"))));

    /// <summary>What moving drones line up with: the ship's centre, the free pivot, and the drones that stay put.</summary>
    private List<Vector2> Anchors(HashSet<int> moving)
    {
        var anchors = new List<Vector2> { Vector2.Zero };
        if (_pivot == PointPivot) anchors.Add(_point);
        for (var i = 0; i < _places.Length; i++)
            if (!moving.Contains(i)) anchors.Add(_places[i]);
        return anchors;
    }

    /// <summary>The selected drones and, when mirroring, their mirror twins that follow them.</summary>
    private HashSet<int> MovingSet()
    {
        var moving = _selection.ToArray();
        var partners = Mirror
            ? moving.Select(i => (Drone: i, Partner: PartnerOf(i))).Where(p => p.Partner >= 0).ToArray()
            : [];
        return MovingSet(moving, partners);
    }

    private static HashSet<int> MovingSet(int[] moving, (int Drone, int Partner)[] partners) =>
        moving.Concat(partners.Select(p => p.Partner)).ToHashSet();

    private bool IsDroneAt(Vector2 place) => _places.Any(p => p.DistanceTo(place) < 0.001f);

    private int DroneAt(Vector2 metres)
    {
        var hit = -1;
        var best = Mathf.Max(DroneRadius * 1.4f, 8f / Scale);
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
