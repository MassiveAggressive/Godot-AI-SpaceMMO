using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The whole star system on one chart (in the <see cref="StarSystemWindow"/>): every map of <see cref="MapCatalog"/>
/// as a hexagon with its code, a line for every pair of linked maps. Each faction has a band of its own (Helion at
/// the top, Vanta in the middle, Kestrel at the bottom) with f-1..f-5 on the left and f-6..f-10 on the right; the
/// shared maps are the larger hexagons: 4-1 between the two halves, the mining maps 4-2 and 4-3 between the bands,
/// 4-4..4-6 on the far right; the pirate maps (5-1 .. 5-6) lie below those, their one-way links drawn as arrows.
/// Bases carry the hangar mark, the current map is lit and
/// hovering a map tells what it is.
/// <para>The wheel zooms around the pointer, dragging (any button) moves the chart, and the buttons in the corner
/// do the same for touch. The chart may be moved past the maps on every side, where later maps will go.</para>
/// <para>While <see cref="Picking"/> (the test jump of debug builds), a press on a map other than the current one (released
/// without dragging) selects it (<see cref="Selected"/>, ringed in amber; <see cref="SelectionChanged"/>).</para>
/// </summary>
[GlobalClass]
public partial class StarSystemMap : Control
{
    private const float HexRadius = 0.5f; // in layout units
    private const float SharedHexRadius = 0.78f;
    private const float PirateHexRadius = 0.6f;
    private static readonly Color PirateColor = new(0.9f, 0.3f, 0.25f);
    /// <summary>Room around the maps the chart can be moved into (for maps added later).</summary>
    private const float Room = 3f;
    private const float MinZoom = 0.6f;
    private const float MaxZoom = 4f;
    private const float ZoomStep = 1.2f;
    private static readonly Color LineColor = new(0.3f, 0.75f, 0.95f, 0.7f);
    private static readonly Color SharedColor = new(0.72f, 0.74f, 0.8f);
    private static readonly Color UberColor = new(1f, 0.35f, 0.85f);
    private static readonly Color MiningColor = new(1f, 0.85f, 0.35f);
    private static readonly Color HereColor = new(0.4f, 1f, 0.55f);
    private static readonly Color Background = new(0.03f, 0.09f, 0.13f, 0.85f);
    private static readonly Color GridColor = new(0.3f, 0.6f, 0.8f, 0.06f);

    /// <summary>Where each map sits, in layout units (x right, y down).</summary>
    private static readonly Dictionary<int, Vector2> Places = Layout();

    // The maps' extent, with room for the hexagons, and how far the chart may be moved.
    private static readonly Rect2 Content = Extent();
    private static readonly Rect2 World = Content.Grow(Room);

    private int _hovered;
    private int _shownMap;
    /// <summary>Zoom over the fitted view (1 shows every map).</summary>
    private float _zoom = 1f;
    /// <summary>The layout point at the middle of the control.</summary>
    private Vector2 _center = Content.GetCenter();
    private bool _dragging;
    private float _dragged;

    private static readonly Color SelectedColor = new(1f, 0.75f, 0.25f);

    /// <summary>The selected map changed (only while <see cref="Picking"/>).</summary>
    public event System.Action? SelectionChanged;

    /// <summary>The map selected for the test jump (0 none).</summary>
    public int Selected { get; private set; }

    /// <summary>Whether a press on a map selects it; turning it off clears the selection.</summary>
    public bool Picking
    {
        get => _picking;
        set
        {
            if (_picking == value) return;
            _picking = value;
            if (!value) Select(0);
            UpdateCursor();
            QueueRedraw();
        }
    }
    private bool _picking;

    public void Select(int mapId)
    {
        if (mapId == Selected) return;
        Selected = mapId;
        QueueRedraw();
        SelectionChanged?.Invoke();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        AddControls();
    }

    /// <summary>Zoom in, zoom out and show everything, in the top right corner.</summary>
    private void AddControls()
    {
        var row = UiKit.Row(4);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        row.GrowHorizontal = GrowDirection.Begin;
        row.OffsetRight = -6;
        row.OffsetTop = 6;
        row.AddChild(CornerButton("+", "Yakınlaştır (fare tekerleği)", () => ZoomAt(Size / 2f, ZoomStep)));
        row.AddChild(CornerButton("−", "Uzaklaştır (fare tekerleği)", () => ZoomAt(Size / 2f, 1f / ZoomStep)));
        row.AddChild(CornerButton("⌂", "Hepsini göster", ShowAll));
        AddChild(row);
    }

    private static Button CornerButton(string text, string tooltip, System.Action pressed)
    {
        var button = UiKit.Button(text, pressed, 28);
        button.CustomMinimumSize = new Vector2(28, 28);
        button.TooltipText = tooltip;
        button.FocusMode = FocusModeEnum.None;
        return button;
    }

    private void ShowAll()
    {
        _zoom = 1f;
        _center = Content.GetCenter();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        var here = NetworkClient.Instance.CurrentMap?.Id ?? 0;
        if (here == _shownMap) return;
        _shownMap = here;
        if (Selected == here) Select(0); // arrived there
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized) QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } wheel:
                ZoomAt(wheel.Position, ZoomStep);
                AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } wheel:
                ZoomAt(wheel.Position, 1f / ZoomStep);
                AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Middle or MouseButton.Right } button:
                if (button.Pressed) _dragged = 0f;
                else if (_picking && button.ButtonIndex == MouseButton.Left && _dragged < 6f
                         && MapAt(button.Position) is var picked and not 0 && picked != _shownMap)
                    Select(picked);
                _dragging = button.Pressed;
                UpdateCursor();
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when _dragging:
                _dragged += motion.Relative.Length();
                if (_dragged >= 6f || !_picking) MoveBy(motion.Relative);
                AcceptEvent();
                break;
            case InputEventMouseMotion motion:
                Hover(MapAt(motion.Position));
                break;
            case InputEventScreenDrag drag:
                MoveBy(drag.Relative);
                AcceptEvent();
                break;
        }
    }

    private void MoveBy(Vector2 pixels)
    {
        _center -= pixels / Scale();
        ClampCenter();
        QueueRedraw();
    }

    private void Hover(int hovered)
    {
        if (hovered == _hovered) return;
        _hovered = hovered;
        TooltipText = hovered == 0 ? "" : Describe(MapCatalog.Get(hovered));
        UpdateCursor();
        QueueRedraw();
    }

    /// <summary>Dragging shows the hand that grabs; picking, the pointing hand over a map that can be picked.</summary>
    private void UpdateCursor() =>
        MouseDefaultCursorShape = _dragging ? CursorShape.Drag
            : _picking && _hovered != 0 && _hovered != _shownMap ? CursorShape.PointingHand
            : CursorShape.Arrow;

    /// <summary>Zooms by <paramref name="factor"/>, keeping the layout point under <paramref name="at"/> in place.</summary>
    private void ZoomAt(Vector2 at, float factor)
    {
        var before = ToLayout(at);
        _zoom = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
        _center += before - ToLayout(at);
        ClampCenter();
        QueueRedraw();
    }

    /// <summary>Keeps the view within the maps and the room around them.</summary>
    private void ClampCenter()
    {
        var half = Size / 2f / Scale();
        static float Clamp(float value, float min, float max, float halfView) =>
            max - min <= halfView * 2 ? (min + max) / 2f : Mathf.Clamp(value, min + halfView, max - halfView);
        _center = new Vector2(
            Clamp(_center.X, World.Position.X, World.End.X, half.X),
            Clamp(_center.Y, World.Position.Y, World.End.Y, half.Y));
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Background);
        DrawGrid();
        var font = GetThemeDefaultFont();

        var drawn = new HashSet<(int, int)>();
        foreach (var map in MapCatalog.All)
        foreach (var gate in map.Gates)
        {
            var pair = map.Id < gate.TargetMapId ? (map.Id, gate.TargetMapId) : (gate.TargetMapId, map.Id);
            if (!drawn.Add(pair)) continue;
            var back = MapCatalog.Get(gate.TargetMapId).FindGate(gate.TargetGateId);
            if (gate.ExitOnly || back is { ExitOnly: true })
            {
                // One way: an arrow from the map whose gate jumps.
                var (from, to) = gate.ExitOnly ? (gate.TargetMapId, map.Id) : (map.Id, gate.TargetMapId);
                DrawOneWay(MapCatalog.Get(from), MapCatalog.Get(to));
            }
            else DrawLine(ToScreen(Places[pair.Item1]), ToScreen(Places[pair.Item2]), LineColor, 1.5f, true);
        }

        var station = UiStyle.Icon("Hangar");
        foreach (var map in MapCatalog.All)
        {
            var center = ToScreen(Places[map.Id]);
            var radius = RadiusOf(map) * Scale();
            var color = ColorOf(map);
            var here = map.Id == _shownMap;
            var hovered = map.Id == _hovered;
            DrawColoredPolygon(Hexagon(center, radius), color.Darkened(0.72f) with { A = 0.95f });
            DrawColoredPolygon(Hexagon(center + new Vector2(0, -radius * 0.12f), radius * 0.78f),
                color.Darkened(0.55f) with { A = 0.5f });
            if (here) DrawPolyline(Hexagon(center, radius + 4f, closed: true), HereColor, 3f, true);
            if (map.Id == Selected) DrawPolyline(Hexagon(center, radius + 4f, closed: true), SelectedColor, 3f, true);
            DrawPolyline(Hexagon(center, radius, closed: true), hovered ? Colors.White : color, hovered ? 2.5f : 1.5f, true);

            var size = Mathf.Clamp((int)(radius * 0.42f), 9, 22);
            var width = font.GetStringSize(map.Name, HorizontalAlignment.Left, -1, size).X;
            var nameAt = center + new Vector2(-width / 2f, map.HasStation ? -radius * 0.02f : size * 0.36f);
            DrawString(font, nameAt, map.Name, HorizontalAlignment.Left, -1, size, here ? HereColor : Colors.White);
            if (map.HasStation && station is not null)
            {
                var icon = size * 0.95f;
                DrawTextureRect(station, new Rect2(center + new Vector2(-icon / 2f, radius * 0.16f), new Vector2(icon, icon)),
                    false, color.Lightened(0.3f));
            }
        }
    }

    /// <summary>A one-way link: a line from hexagon edge to hexagon edge with an arrowhead at <paramref name="to"/>.</summary>
    private void DrawOneWay(MapDefinition from, MapDefinition to)
    {
        var a = ToScreen(Places[from.Id]);
        var b = ToScreen(Places[to.Id]);
        var direction = (b - a).Normalized();
        var start = a + direction * RadiusOf(from) * Scale() * 0.9f;
        var tip = b - direction * RadiusOf(to) * Scale() * 0.9f;
        var color = PirateColor with { A = 0.85f };
        DrawLine(start, tip, color, 1.5f, true);
        var head = Mathf.Clamp(Scale() * 0.16f, 6f, 16f);
        var side = new Vector2(-direction.Y, direction.X) * head * 0.5f;
        DrawColoredPolygon([tip, tip - direction * head + side, tip - direction * head - side], color);
    }

    /// <summary>A faint square grid over the whole movable area, so moving the chart shows.</summary>
    private void DrawGrid()
    {
        for (var x = Mathf.Ceil(World.Position.X); x <= World.End.X; x++)
            DrawLine(ToScreen(new Vector2(x, World.Position.Y)), ToScreen(new Vector2(x, World.End.Y)), GridColor);
        for (var y = Mathf.Ceil(World.Position.Y); y <= World.End.Y; y++)
            DrawLine(ToScreen(new Vector2(World.Position.X, y)), ToScreen(new Vector2(World.End.X, y)), GridColor);
    }

    /// <summary>A flat-topped hexagon's corners (closed repeats the first one, for an outline).</summary>
    private static Vector2[] Hexagon(Vector2 center, float radius, bool closed = false)
    {
        var points = new Vector2[closed ? 7 : 6];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = Mathf.Tau / 6f * (i % 6);
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        return points;
    }

    private static float RadiusOf(MapDefinition map) =>
        map.Pirate ? PirateHexRadius : map.Owner is null ? SharedHexRadius : HexRadius;

    /// <summary>The map whose hexagon is under <paramref name="point"/>, or 0.</summary>
    private int MapAt(Vector2 point)
    {
        foreach (var map in MapCatalog.All)
            if (ToScreen(Places[map.Id]).DistanceTo(point) <= RadiusOf(map) * Scale() * 0.92f) return map.Id;
        return 0;
    }

    /// <summary>Pixels per layout unit: the scale that shows every map, times the zoom.</summary>
    private float Scale() => Mathf.Min(Size.X / Content.Size.X, Size.Y / Content.Size.Y) * _zoom;

    private Vector2 ToScreen(Vector2 place) => Size / 2f + (place - _center) * Scale();

    private Vector2 ToLayout(Vector2 screen) => _center + (screen - Size / 2f) / Scale();

    private static Color ColorOf(MapDefinition map) => map.Owner switch
    {
        Faction.Helion => new Color(1f, 0.72f, 0.3f),
        Faction.Vanta => new Color(0.72f, 0.48f, 1f),
        Faction.Kestrel => new Color(0.35f, 0.9f, 0.8f),
        _ => map.Pirate ? PirateColor : map.Id == MapCatalog.UberMap ? UberColor
            : map.Id is MapCatalog.MiningMap or MapCatalog.RichMiningMap ? MiningColor : SharedColor,
    };

    /// <summary>What the tooltip says about a map.</summary>
    private static string Describe(MapDefinition map)
    {
        var lines = new List<string> { map.Name };
        if (map.Owner is { } owner) lines.Add(Factions.Name(owner));
        else lines.Add(map.Pirate ? "Korsan bölgesi: yalnızca 4-6'dan, tek yönlü" : "Ortak bölge");
        if (map.HomeOf is not null) lines.Add("Ana üs: yeni pilotlar burada başlar");
        else if (map.Outpost) lines.Add("Karakol: güvenli bölge ve mağaza, hangar yok; kristaller burada Enerjiye çevrilir");
        else if (map.HasStation) lines.Add("Üs: istasyon, hangar ve güvenli bölge");
        if (map.Id == MapCatalog.PirateFields) lines.Add("Kristal alanları; çıkış kapısı 4-6'ya");
        if (map.Id == MapCatalog.UberMap) lines.Add("Bütün uber yaratıklar yalnızca burada");
        else if (map.Id == MapCatalog.DeepMap) lines.Add("En güçlü bosslar; korsanlara giden kapı");
        else if (map.Id is MapCatalog.MiningMap or MapCatalog.RichMiningMap) lines.Add("Madencilik haritası: değerli madenler");
        else if (map.Id == MapCatalog.PirateLair) lines.Add("En güçlü korsanlar; çıkış kapısı 4-5'e");
        lines.Add($"Kademe {map.Tier}");
        if (map.Id == NetworkClient.Instance.CurrentMap?.Id) lines.Add("Buradasın");
        return string.Join("\n", lines);
    }

    private static Dictionary<int, Vector2> Layout()
    {
        // Three bands (Helion on top, Vanta in the middle, Kestrel below): the starting maps on the left, 4-1, the high maps,
        // 4-4 on the right; the mining maps 4-2 and 4-3 lie between the bands, the pirates below the far right.
        const float band = 4.6f;
        const float middle = 1f + band;
        var places = new Dictionary<int, Vector2>
        {
            [MapCatalog.Crossing] = new(5f, middle),
            [MapCatalog.MiningMap] = new(8.6f, middle - band / 2f),
            [MapCatalog.RichMiningMap] = new(8.6f, middle + band / 2f),
            [MapCatalog.OuterCrossing] = new(12.4f, middle),
            [MapCatalog.UberMap] = new(14.6f, middle),
            [MapCatalog.DeepMap] = new(16.9f, middle),
            [MapCatalog.PirateGate] = new(18.4f, middle + 1.7f),
            [MapCatalog.PirateNorth] = new(18.7f, middle + 3.5f),
            [MapCatalog.PirateSouth] = new(17.1f, middle + 2.7f),
            [MapCatalog.PirateOutpost] = new(17.2f, middle + 4.4f),
            [MapCatalog.PirateFields] = new(15.6f, middle + 2.6f),
            [MapCatalog.PirateLair] = new(14.8f, middle + 4.2f),
        };
        var spots = new Dictionary<int, Vector2>
        {
            [1] = new(0f, 1f), [2] = new(1.2f, 0.3f), [3] = new(1.2f, 1.7f), [4] = new(2.6f, 0.3f), [5] = new(2.6f, 1.7f),
            [6] = new(7.2f, 1f), [7] = new(8.4f, 0.3f), [8] = new(8.4f, 1.7f), [9] = new(9.9f, 0.3f), [10] = new(9.9f, 1.7f),
        };
        for (var i = 0; i < Factions.All.Count; i++)
        {
            var region = MapCatalog.RegionOf(Factions.All[i]);
            foreach (var (number, at) in spots)
                places[MapCatalog.IdOf(region, number)] = at + new Vector2(0, band * i);
        }
        return places;
    }

    private static Rect2 Extent()
    {
        var first = true;
        var rect = new Rect2();
        foreach (var place in Places.Values)
        {
            rect = first ? new Rect2(place, Vector2.Zero) : rect.Expand(place);
            first = false;
        }
        return rect.Grow(SharedHexRadius + 0.3f);
    }
}
