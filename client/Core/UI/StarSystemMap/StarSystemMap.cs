using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star chart (in the <see cref="StarSystemWindow"/>): two pictures of the systems of <see cref="StarSystemCatalog"/>
/// that melt into each other as it zooms (<see cref="_detail"/>), as in EVE Online.
/// <para>Up close a system is a star with its maps as planets, every planet on its own orbit, and a line for every pair of
/// linked maps. Links between systems are thicker, with a ring at both ends; the pirates' one-way links are arrows. Bases
/// carry the hangar mark, the current map is ringed in green and hovering a map tells what it is. Moons circle their
/// planets, each on an orbit of its own (<see cref="PlaceMoons"/>).</para>
/// <para>From afar only the stars are left, as dots of a fixed size with their names, joined star to star by the links
/// between systems; the current system's star is ringed in green.</para>
/// <para>It opens on the system the player is in. The wheel zooms around the pointer, dragging (any button) moves the
/// chart, pressing a star from afar flies to that system, and the buttons in the corner do the same for touch.</para>
/// <para>While <see cref="Picking"/> (the test jump of debug builds), a press on a map other than the current one (released
/// without dragging) selects it (<see cref="Selected"/>, ringed in amber; <see cref="SelectionChanged"/>).</para>
/// </summary>
[GlobalClass]
public partial class StarSystemMap : Control
{
    /// <summary>Where a system's star is and, from the innermost planet outward, each orbit's radius and the planet's
    /// angle on it (degrees, clockwise from the right), in layout units.</summary>
    private sealed record Chart(Vector2 Star, Color Light, (float Orbit, float Angle)[] Planets)
    {
        public float Radius => Planets[^1].Orbit;
    }

    private const float StarRadius = 26f;
    /// <summary>Room around a system for its name and its outermost planet.</summary>
    private const float SystemMargin = 62f;
    /// <summary>A star's radius on the chart of stars, in pixels at any zoom.</summary>
    private const float StarDot = 5f;
    /// <summary>The planets are gone when the view is this many times closer than the whole galaxy, and whole when it is
    /// at this share of the view that shows the widest system.</summary>
    private const float StarsOnlyZoom = 1.15f, WholeSystemZoom = 0.9f;
    /// <summary>From this detail on the pointer finds maps, below it systems.</summary>
    private const float MapDetail = 0.5f;
    /// <summary>Pixels per layout unit from which the moons are named too.</summary>
    private const float MoonNameScale = 0.55f;
    /// <summary>How long the view takes to a new zoom and to another system.</summary>
    private const float ZoomSeconds = 0.22f, FlySeconds = 0.6f;
    private const float MaxScale = 4f;
    private const float ZoomStep = 1.2f;
    private static readonly Color PirateColor = new(0.94f, 0.34f, 0.29f);
    private static readonly Color SharedColor = new(0.72f, 0.74f, 0.8f);
    private static readonly Color HereColor = new(0.4f, 1f, 0.55f);
    private static readonly Color SelectedColor = new(1f, 0.75f, 0.25f);
    private static readonly Color Background = new(0.016f, 0.027f, 0.05f, 0.94f);

    private static readonly Dictionary<StarSystemDefinition, Chart> Charts = Layout();

    /// <summary>Maps whose name goes beside (or above) their planet, because a link leaves it below.</summary>
    private static readonly Dictionary<int, Vector2> NameSides = new()
    {
        [MapCatalog.Crossing] = Vector2.Left,
        [MapCatalog.PirateGate] = Vector2.Right,
        [MapCatalog.IdOf(3, 5)] = Vector2.Up,
        [MapCatalog.IdOf(3, 6)] = Vector2.Up,
    };

    /// <summary>Where each map sits, in layout units (x right, y down).</summary>
    private static readonly Dictionary<int, Vector2> Places = PlaceMoons(Charts.SelectMany(pair => pair.Key.Planets.Select((id, i) =>
        (id, At: pair.Value.Star + Vector2.Right.Rotated(Mathf.DegToRad(pair.Value.Planets[i].Angle)) * pair.Value.Planets[i].Orbit)))
        .ToDictionary(p => p.id, p => p.At));

    private static readonly Rect2 Galaxy = Charts.Values.Select(FrameOf).Aggregate((a, b) => a.Merge(b)).Grow(20f);

    private static readonly float WidestSystem = Charts.Values.Max(chart => FrameOf(chart).Size.X);

    /// <summary>The links between systems, once a pair.</summary>
    private static readonly List<(StarSystemDefinition From, StarSystemDefinition To)> SystemLinks = MapCatalog.All
        .SelectMany(map => map.Gates.Where(gate => StarSystemCatalog.LeavesSystem(map.Id, gate) && map.Id < gate.TargetMapId)
            .Select(gate => (StarSystemCatalog.Of(map.Id), StarSystemCatalog.Of(gate.TargetMapId)))).ToList();

    /// <summary>The side of its star a system's name is on from afar: the first one no link leaves by.</summary>
    private static readonly Dictionary<StarSystemDefinition, Vector2> StarNameSides = Charts.Keys.ToDictionary(system => system, system =>
        new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right }.FirstOrDefault(side => NeighboursOf(system)
            .All(other => side.Dot((Charts[other].Star - Charts[system].Star).Normalized()) < 0.5f), Vector2.Up));

    private int _hovered;
    private StarSystemDefinition? _hoveredSystem;
    private int _shownMap;
    /// <summary>Pixels per layout unit.</summary>
    private float _scale = 1f;
    /// <summary>The layout point at the middle of the control.</summary>
    private Vector2 _center = Galaxy.GetCenter();
    /// <summary>1 with the planets, moons, orbits and links within systems in full view, 0 with only the stars and the
    /// links between them; in between they fade.</summary>
    private float _detail = 1f;
    /// <summary>The view is on its way between these two (<see cref="MoveTo"/>) while <see cref="_moved"/> is below 1.</summary>
    private (Vector2 Center, float Scale) _from, _to;
    private float _moved = 1f, _moveSeconds = ZoomSeconds;
    /// <summary>Where the pointer is on the chart, null while it is elsewhere.</summary>
    private Vector2? _pointer;
    /// <summary>What the view was last fitted to, until it is moved by hand; refitted when the window changes size.</summary>
    private Rect2? _fitted;
    private bool _dragging;
    private float _dragged;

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
        VisibilityChanged += OnVisibilityChanged;
        MouseExited += () => HoverAt(null);
        ShowHere(0f);
    }

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree()) ShowHere(0f);
    }

    /// <summary>The view buttons in the top right corner.</summary>
    private void AddControls()
    {
        var row = UiKit.Row(4);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        row.GrowHorizontal = GrowDirection.Begin;
        row.OffsetRight = -6;
        row.OffsetTop = 6;
        row.AddChild(CornerButton("Burası", "Bulunduğun sistemi göster", () => ShowHere()));
        row.AddChild(CornerButton("Galaksi", "Yıldızları ve aralarındaki bağlantıları göster", () => Fit(Galaxy)));
        row.AddChild(CornerButton("+", "Yakınlaştır (fare tekerleği)", () => ZoomAt(Size / 2f, ZoomStep)));
        row.AddChild(CornerButton("−", "Uzaklaştır (fare tekerleği)", () => ZoomAt(Size / 2f, 1f / ZoomStep)));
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

    /// <summary>Shows the system the player is in (the whole galaxy before joining).</summary>
    private void ShowHere(float seconds = FlySeconds) =>
        Fit(NetworkClient.Instance.CurrentMap is { } map ? FrameOf(Charts[StarSystemCatalog.Of(map.Id)]) : Galaxy, seconds);

    /// <summary>Makes the view as large as shows all of <paramref name="area"/>.</summary>
    private void Fit(Rect2 area, float seconds = FlySeconds)
    {
        _fitted = area;
        MoveTo(area.GetCenter(), FitScale(area), seconds);
    }

    /// <summary>Takes the view there in <paramref name="seconds"/> (0 at once).</summary>
    private void MoveTo(Vector2 center, float scale, float seconds)
    {
        _from = (_center, _scale);
        _to = (center, scale);
        _moveSeconds = seconds;
        _moved = seconds > 0f ? 0f : 1f;
        if (seconds <= 0f) SetView(center, scale);
    }

    private void SetView(Vector2 center, float scale)
    {
        _center = center;
        _scale = scale;
        _detail = DetailAt(scale);
        QueueRedraw();
    }

    /// <summary>The next step of the view's way: quick at first, then slowing down.</summary>
    private void Move(float delta)
    {
        if (_moved >= 1f) return;
        _moved = Mathf.Min(1f, _moved + delta / _moveSeconds);
        var way = 1f - Mathf.Pow(1f - _moved, 3f);
        var scale = _moved >= 1f ? _to.Scale : _from.Scale * Mathf.Pow(_to.Scale / _from.Scale, way);
        // Moving the middle in step with 1 / scale keeps one point of the screen still: the one under the pointer.
        var (start, end) = (1f / _from.Scale, 1f / _to.Scale);
        if (Mathf.Abs(end - start) > start * 0.01f) way = (1f / scale - start) / (end - start);
        SetView(_from.Center.Lerp(_to.Center, way), scale);
        if (_pointer is { } pointer) HoverAt(pointer);
    }

    /// <summary>How much of the systems shows at a zoom, for the window's size.</summary>
    private float DetailAt(float scale)
    {
        var none = FitScale(Galaxy) * StarsOnlyZoom;
        var whole = Mathf.Max(none * 1.05f, FitScale(new Rect2(0f, 0f, WidestSystem, WidestSystem)) * WholeSystemZoom);
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp(Mathf.Log(scale / none) / Mathf.Log(whole / none), 0f, 1f));
    }

    private float FitScale(Rect2 area) => Mathf.Max(0.01f, Mathf.Min(Size.X / area.Size.X, Size.Y / area.Size.Y));

    /// <summary>A system with its orbits and its name.</summary>
    private static Rect2 FrameOf(Chart chart) => new Rect2(chart.Star, Vector2.Zero).Grow(chart.Radius + SystemMargin);

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        Move((float)delta);
        var here = NetworkClient.Instance.CurrentMap?.Id ?? 0;
        if (here == _shownMap) return;
        // Follow the player into another system, unless the chart was moved by hand.
        var moved = here != 0 && (_shownMap == 0 || StarSystemCatalog.Of(here) != StarSystemCatalog.Of(_shownMap));
        _shownMap = here;
        if (Selected == here) Select(0); // arrived there
        if (moved && _fitted is not null) ShowHere();
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationResized) return;
        if (_fitted is { } area) Fit(area, 0f);
        else MoveTo(_center, _scale, 0f);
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
                else if (button.ButtonIndex == MouseButton.Left && _dragged < 6f) Press(button.Position);
                _dragging = button.Pressed;
                UpdateCursor();
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when _dragging:
                _dragged += motion.Relative.Length();
                if (_dragged >= 6f) MoveBy(motion.Relative);
                AcceptEvent();
                break;
            case InputEventMouseMotion motion:
                HoverAt(motion.Position);
                break;
            case InputEventScreenDrag drag:
                MoveBy(drag.Relative);
                AcceptEvent();
                break;
        }
    }

    /// <summary>From afar a press flies to the system under it; up close it selects the map under it.</summary>
    private void Press(Vector2 at)
    {
        if (SystemAt(at) is { } system) Fit(FrameOf(Charts[system]));
        else if (_picking && MapAt(at) is var picked and not 0 && picked != _shownMap) Select(picked);
    }

    private void MoveBy(Vector2 pixels)
    {
        _fitted = null;
        MoveTo(ClampCenter(_center - pixels / _scale), _scale, 0f);
    }

    private void HoverAt(Vector2? point)
    {
        _pointer = point;
        var map = point is { } at ? MapAt(at) : 0;
        var system = point is { } place ? SystemAt(place) : null;
        if (map == _hovered && system == _hoveredSystem) return;
        _hovered = map;
        _hoveredSystem = system;
        TooltipText = map != 0 ? Describe(MapCatalog.Get(map)) : system is not null ? Describe(system) : "";
        UpdateCursor();
        QueueRedraw();
    }

    /// <summary>Dragging shows the hand that grabs; the pointing hand is over a system to fly to and, picking, over a map
    /// that can be picked.</summary>
    private void UpdateCursor() =>
        MouseDefaultCursorShape = _dragging ? CursorShape.Drag
            : _hoveredSystem is not null || _picking && _hovered != 0 && _hovered != _shownMap ? CursorShape.PointingHand
            : CursorShape.Arrow;

    /// <summary>Zooms by <paramref name="factor"/>, keeping the layout point under <paramref name="at"/> in place. Turning
    /// the wheel on while the view still moves adds up.</summary>
    private void ZoomAt(Vector2 at, float factor)
    {
        _fitted = null;
        var smallest = FitScale(Galaxy) * 0.8f;
        var scale = Mathf.Clamp((_moved < 1f ? _to.Scale : _scale) * factor, smallest, Mathf.Max(smallest, MaxScale));
        MoveTo(ClampCenter(ToLayout(at) - (at - Size / 2f) / scale), scale, ZoomSeconds);
    }

    /// <summary>Keeps the middle of the view within the galaxy.</summary>
    private static Vector2 ClampCenter(Vector2 center) => center.Clamp(Galaxy.Position, Galaxy.End);

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Background);
        var font = GetThemeDefaultFont();
        foreach (var (system, chart) in Charts)
        {
            var star = ToScreen(chart.Star);
            var color = ColorOf(system);
            if (_detail <= 0f) break;
            DrawCircle(star, (chart.Radius + 24f) * _scale, color with { A = 0.05f * _detail });
            foreach (var (orbit, _) in chart.Planets)
                DrawArc(star, orbit * _scale, 0f, Mathf.Tau, 96, color with { A = 0.24f * _detail }, 1f, true);
        }
        DrawLinks();
        foreach (var (system, chart) in Charts)
        {
            var star = ToScreen(chart.Star);
            var radius = StarSize;
            for (var i = 4; i >= 1; i--) DrawCircle(star, radius * (1f + i * 0.35f), chart.Light with { A = 0.08f });
            DrawCircle(star, radius, chart.Light, antialiased: true);
            DrawCircle(star, radius * 0.6f, chart.Light.Lightened(0.7f), antialiased: true);
            if (system == _hoveredSystem) DrawArc(star, radius + 9f, 0f, Mathf.Tau, 48, Colors.White, 1.5f, true);
            if (_shownMap != 0 && system == StarSystemCatalog.Of(_shownMap))
                DrawArc(star, radius + 5f, 0f, Mathf.Tau, 48, HereColor with { A = 1f - _detail }, 2f, true);
        }
        if (_detail > 0f)
        {
            foreach (var map in MapCatalog.All) DrawPlanet(map);
            foreach (var map in MapCatalog.All) DrawName(font, map);
        }
        foreach (var (system, chart) in Charts)
        {
            // Beside the dot from afar, clear of the whole system up close.
            var size = Mathf.RoundToInt(Mathf.Lerp(15f, 18f, _detail));
            var side = StarNameSides[system];
            var width = font.GetStringSize(system.Name, HorizontalAlignment.Left, -1, size).X;
            var far = ToScreen(chart.Star) + side * new Vector2(StarSize + 12f + width / 2f, StarSize + 18f);
            var near = ToScreen(chart.Star + new Vector2(0f, NameBelow(system, chart) * (chart.Radius + 34f)));
            DrawText(font, system.Name, far.Lerp(near, _detail), size, ColorOf(system));
        }
    }

    /// <summary>A star's radius in pixels: a dot from afar, in proportion to its system up close.</summary>
    private float StarSize => Mathf.Lerp(StarDot, StarRadius * _scale, _detail);

    /// <summary>1 (below the system) if its exit planet with its links lies at the top, otherwise -1 (above it).</summary>
    private static int NameBelow(StarSystemDefinition system, Chart chart) =>
        Places[system.ExitPlanet].Y < chart.Star.Y - chart.Radius * 0.9f ? 1 : -1;

    private void DrawLinks()
    {
        foreach (var map in MapCatalog.All)
        foreach (var gate in map.Gates)
        {
            if (gate.ExitOnly) continue; // drawn from the side that jumps
            var far = StarSystemCatalog.LeavesSystem(map.Id, gate);
            if (!far && _detail <= 0f) continue;
            var target = MapCatalog.Get(gate.TargetMapId);
            var oneWay = target.FindGate(gate.TargetGateId) is { ExitOnly: true };
            if (!oneWay && map.Id > target.Id) continue; // once a pair
            var color = oneWay || target.Pirate ? PirateColor : ColorOf(StarSystemCatalog.Of(map.Id));
            var a = Places[map.Id];
            var b = Places[target.Id];
            if (target.IsMoon)
            {
                DrawArc(ToScreen(a), a.DistanceTo(b) * _scale, 0f, Mathf.Tau, 48, Colors.White with { A = 0.13f * _detail }, 1f, true);
                DrawDashedLine(ToScreen(a), ToScreen(b), color with { A = 0.55f * _detail }, 1f, 3f, antialiased: true);
                continue;
            }
            // From afar a link between systems joins their stars, up close the planets its gates are on.
            var (reachA, reachB) = ((RadiusOf(map) + 5f) * _scale, (RadiusOf(target) + 5f) * _scale);
            if (far)
            {
                a = Charts[StarSystemCatalog.Of(map.Id)].Star.Lerp(a, _detail);
                b = Charts[StarSystemCatalog.Of(target.Id)].Star.Lerp(b, _detail);
                (reachA, reachB) = (Mathf.Lerp(StarDot + 8f, reachA, _detail), Mathf.Lerp(StarDot + 8f, reachB, _detail));
            }
            // The arrow from 5-5 would run over the star's inner planets: it bends around them.
            var bend = map.Id == MapCatalog.PirateFields ? new Vector2(-10f, 795f) : (a + b) / 2f;
            var from = ToScreen(a) + (bend - a).Normalized() * reachA;
            var to = ToScreen(b) + (bend - b).Normalized() * reachB;
            var middle = ToScreen(bend);
            var points = Enumerable.Range(0, 17).Select(i => i / 16f)
                .Select(t => from.Lerp(middle, t).Lerp(middle.Lerp(to, t), t)).ToArray();
            DrawPolyline(points, color with { A = far ? Mathf.Lerp(0.7f, 0.95f, _detail) : (oneWay ? 0.95f : 0.6f) * _detail },
                far ? Mathf.Lerp(1.5f, 3f, _detail) : 1.5f, true);
            if (oneWay)
            {
                var direction = (to - middle).Normalized();
                var head = Mathf.Clamp(15f * _scale, 6f, 18f);
                var side = direction.Orthogonal() * head * 0.45f;
                DrawColoredPolygon([to, to - direction * head + side, to - direction * head - side], color with { A = _detail });
            }
            else if (far && _detail > 0.5f) // gone before the link has left its planets
                foreach (var (end, toward) in new[] { (from, middle), (to, middle) })
                {
                    var ring = Mathf.Max(3f, 6f * _scale);
                    var at = end + (toward - end).Normalized() * ring;
                    DrawCircle(at, ring, Background with { A = 2f * _detail - 1f });
                    DrawArc(at, ring, 0f, Mathf.Tau, 24, color with { A = 2f * _detail - 1f }, 2f, true);
                }
        }
    }

    /// <summary>A planet lit from its star's side, with its marks (current, selected, under the pointer).</summary>
    private void DrawPlanet(MapDefinition map)
    {
        var center = ToScreen(Places[map.Id]);
        var radius = Mathf.Max(RadiusOf(map) * _scale, map.IsMoon ? 1.5f : 3.5f);
        var (surface, ring) = LookOf(map);
        DrawCircle(center, radius, surface with { A = _detail }, antialiased: true);
        if (radius > 6f)
        {
            // The night side: the half away from the star, bounded by a curved edge.
            var away = (Places[map.Id] - Charts[StarSystemCatalog.Of(map.Id)].Star).Angle();
            var night = new List<Vector2>();
            for (var i = 0; i <= 16; i++) night.Add(center + Vector2.Right.Rotated(away - Mathf.Pi / 2f + Mathf.Pi * i / 16f) * radius);
            for (var i = 15; i > 0; i--)
            {
                var across = Mathf.Pi / 2f - Mathf.Pi * i / 16f;
                night.Add(center + new Vector2(-Mathf.Cos(across) * 0.3f, -Mathf.Sin(across)).Rotated(away) * radius);
            }
            DrawColoredPolygon(night.ToArray(), new Color(0.01f, 0.015f, 0.04f, 0.62f * _detail));
            if (ring is { } color)
                DrawPolyline(Enumerable.Range(0, 33).Select(i => Mathf.Tau * (i / 32f * 0.62f - 0.06f))
                    .Select(t => center + new Vector2(Mathf.Cos(t) * 1.75f, Mathf.Sin(t) * 0.5f).Rotated(-0.35f) * radius).ToArray(),
                    color with { A = _detail }, Mathf.Max(1.5f, radius * 0.22f), true);
        }
        void Mark(Color color, float gap) => DrawArc(center, radius + gap, 0f, Mathf.Tau, 48, color with { A = _detail }, 2.5f, true);
        if (map.Id == _hovered) Mark(Colors.White, 4f);
        if (map.Id == Selected) Mark(SelectedColor, 4f);
        if (map.Id == _shownMap) Mark(HereColor, 4f);
    }

    /// <summary>The names fade before the planets do, so they never crowd the small ones.</summary>
    private void DrawName(Font font, MapDefinition map)
    {
        var shown = Mathf.Clamp((_detail - 0.4f) / 0.5f, 0f, 1f);
        if (map.Planet is { } planet)
        {
            shown *= Mathf.Clamp((_scale / MoonNameScale - 0.9f) / 0.1f, 0f, 1f);
            if (shown <= 0f) return;
            var small = Mathf.Clamp((int)(13f * Mathf.Sqrt(_scale)), 10, 18);
            var place = Places[map.Id] + MoonNameOffset(Places[map.Id] - Places[planet]);
            DrawText(font, map.Name, ToScreen(place), small, map.Id == _shownMap ? HereColor with { A = shown } : Colors.White with { A = 0.8f * shown });
            return;
        }
        if (shown <= 0f) return;
        var size = Mathf.Clamp((int)(17f * Mathf.Sqrt(_scale)), 12, 24);
        var side = NameSides.GetValueOrDefault(map.Id, Vector2.Down);
        var reach = RadiusOf(map) * _scale + 4f;
        var at = ToScreen(Places[map.Id]) + side * new Vector2(reach + size, reach + size * 0.7f);
        var width = DrawText(font, map.Name, at, size, map.Id == _shownMap ? HereColor with { A = shown } : Colors.White with { A = shown });
        if (map.HasStation && UiStyle.Icon("Hangar") is { } station)
            DrawTextureRect(station, new Rect2(at + new Vector2(width / 2f + 4f, -size / 2f), new Vector2(size, size)), false,
                ColorOf(StarSystemCatalog.Of(map.Id)).Lightened(0.3f) with { A = shown });
    }

    /// <summary>Outlined text centred on <paramref name="at"/>; returns its width.</summary>
    private float DrawText(Font font, string text, Vector2 at, int size, Color color)
    {
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var start = at + new Vector2(-width / 2f, size * 0.36f);
        DrawStringOutline(font, start, text, HorizontalAlignment.Left, -1, size, 5, Background with { A = Background.A * color.A });
        DrawString(font, start, text, HorizontalAlignment.Left, -1, size, color);
        return width;
    }

    /// <summary>A planet's size on the chart: the gas giants and the shared system's wide maps are larger.</summary>
    private static float RadiusOf(MapDefinition map) =>
        map.IsMoon ? 9f : map.Owner is not null && MapCatalog.NumberOf(map.Id) is 3 or 8 ? 25f : map.Owner is null && !map.Pirate ? 20f : 17f;

    /// <summary>The system around <paramref name="point"/> while the chart shows stars rather than maps.</summary>
    private StarSystemDefinition? SystemAt(Vector2 point)
    {
        if (_detail >= MapDetail) return null;
        var at = ToLayout(point);
        var (system, chart) = Charts.MinBy(pair => pair.Value.Star.DistanceTo(at));
        return chart.Star.DistanceTo(at) <= chart.Radius ? system : null;
    }

    /// <summary>The map whose planet is under <paramref name="point"/>, or 0; none while only the stars show.</summary>
    private int MapAt(Vector2 point)
    {
        if (_detail < MapDetail) return 0;
        var (nearest, best) = (0, 5f);
        foreach (var map in MapCatalog.All)
        {
            var distance = ToScreen(Places[map.Id]).DistanceTo(point) - RadiusOf(map) * _scale;
            if (distance <= best) (nearest, best) = (map.Id, distance);
        }
        return nearest;
    }

    private Vector2 ToScreen(Vector2 place) => Size / 2f + (place - _center) * _scale;

    private Vector2 ToLayout(Vector2 screen) => _center + (screen - Size / 2f) / _scale;

    private static Color ColorOf(StarSystemDefinition system) => system.Owner switch
    {
        Faction.Helion => new Color(1f, 0.72f, 0.3f),
        Faction.Vanta => new Color(0.72f, 0.48f, 1f),
        Faction.Kestrel => new Color(0.35f, 0.9f, 0.8f),
        _ => system == StarSystemCatalog.Pirates ? PirateColor : SharedColor,
    };

    /// <summary>A planet's colour on the chart, and that of its ring if it has one.</summary>
    private static (Color Surface, Color? Ring) LookOf(MapDefinition map)
    {
        if (map.IsMoon)
            return (map.MoonJob == MoonJob.Hunting ? new Color("b06a4c") : map.Pirate ? new Color("9a6fd0") : new Color("a9adb8"), null);
        if (map.Owner is not null)
            return MapCatalog.NumberOf(map.Id) switch
            {
                1 => (new Color("2f6fb8"), null), // earthlike
                2 => (new Color("b8512f"), null), // red desert
                3 => (new Color("d3a56e"), null), // gas giant
                4 => (new Color("6b4a3c"), null), // volcanic
                5 => (new Color("67c3d8"), null), // ice giant
                6 => (new Color("cfe2ec"), null), // ice
                7 => (new Color("cbb482"), new Color("e6cf9a")), // ringed
                8 => (new Color("5568b8"), null), // stormy gas giant
                9 => (new Color("d1502a"), null), // lava
                _ => (new Color("8a94a6"), null), // city lights, metal
            };
        return map.Id switch
        {
            MapCatalog.Crossing => (new Color("a08c67"), null),
            MapCatalog.MiningMap => (new Color("917a5f"), new Color("a8937c")),
            MapCatalog.RichMiningMap => (new Color("b8963f"), new Color("d8b45a")),
            MapCatalog.OuterCrossing => (new Color("5c6590"), null),
            MapCatalog.UberMap => (new Color("c04bb0"), null),
            MapCatalog.DeepMap => (new Color("4a4b5c"), null),
            MapCatalog.PirateFields => (new Color("9a6fd0"), null),
            MapCatalog.PirateOutpost => (new Color("8a94a6"), null),
            _ => (new Color("a84a35"), null),
        };
    }

    private static IEnumerable<StarSystemDefinition> NeighboursOf(StarSystemDefinition system) =>
        SystemLinks.Where(link => link.From == system).Select(link => link.To)
            .Concat(SystemLinks.Where(link => link.To == system).Select(link => link.From));

    /// <summary>What the tooltip says about a system.</summary>
    private static string Describe(StarSystemDefinition system)
    {
        var moons = MapCatalog.All.Count(map => map.IsMoon && StarSystemCatalog.Of(map.Id) == system);
        var lines = new List<string>
        {
            system.Name,
            system.Owner is { } owner ? Factions.Name(owner) : system == StarSystemCatalog.Pirates ? "Korsan bölgesi" : "Ortak bölge",
            $"{system.Planets.Count} gezegen, {moons} uydu",
            "Komşuları: " + string.Join(", ", NeighboursOf(system).Select(other => other.Name)),
        };
        if (NetworkClient.Instance.CurrentMap is { } here && StarSystemCatalog.Of(here.Id) == system) lines.Add("Buradasın");
        return string.Join("\n", lines);
    }

    /// <summary>What the tooltip says about a map.</summary>
    private static string Describe(MapDefinition map)
    {
        var system = StarSystemCatalog.Of(map.Id);
        var lines = new List<string> { $"{map.Name} · {system.Name}" };
        if (map.Owner is { } owner) lines.Add(Factions.Name(owner));
        else lines.Add(map.Pirate ? "Korsan bölgesi: içerideki kapılar tek yönlü" : "Ortak bölge");
        if (map.IsMoon)
            lines.Add($"{MapCatalog.MoonTitle(map)}: " + (map.MoonJob == MoonJob.Hunting ? "kalabalık sürüler, maden yok"
                : map.Pirate ? "küçük kristal alanları, az korsan" : "bol maden, az yaratık"));
        if (map.HomeOf is not null) lines.Add("Ana üs: yeni pilotlar burada başlar");
        else if (map.Outpost) lines.Add("Karakol: güvenli bölge ve mağaza, hangar yok; kristaller burada Enerjiye çevrilir");
        else if (map.HasStation) lines.Add("Üs: istasyon, hangar ve güvenli bölge");
        if (map.Id == MapCatalog.PirateFields) lines.Add("Kristal alanları");
        else if (map.Id == MapCatalog.UberMap) lines.Add("Bütün uber yaratıklar yalnızca burada");
        else if (map.Id == MapCatalog.DeepMap) lines.Add("En güçlü bosslar");
        else if (map.Id is MapCatalog.MiningMap or MapCatalog.RichMiningMap) lines.Add("Madencilik haritası: değerli madenler");
        else if (map.Id == MapCatalog.PirateLair) lines.Add("En güçlü korsanlar");
        if (map.Id == system.ExitPlanet)
            lines.Add("Sistemin dış portalı: " + string.Join(", ", map.Gates.Where(gate => StarSystemCatalog.LeavesSystem(map.Id, gate))
                .Select(gate => $"{MapCatalog.Get(gate.TargetMapId).Name} ({StarSystemCatalog.Of(gate.TargetMapId).Name})")));
        lines.Add($"Kademe {map.Tier}");
        if (map.Id == NetworkClient.Instance.CurrentMap?.Id) lines.Add("Buradasın");
        return string.Join("\n", lines);
    }

    /// <summary>Where a moon's name goes from the moon: outward, away from its planet.</summary>
    private static Vector2 MoonNameOffset(Vector2 fromPlanet) => fromPlanet.Normalized() * new Vector2(38f, 22f);

    /// <summary>
    /// Adds the moons to the planets' places: each on an orbit of its own around its planet, at the angle that keeps it
    /// and its name clearest of stars, planets with their names, links and the moons placed before it.
    /// </summary>
    private static Dictionary<int, Vector2> PlaceMoons(Dictionary<int, Vector2> places)
    {
        var planets = MapCatalog.All.Where(map => !map.IsMoon).ToList();
        var links = planets.SelectMany(map => map.Gates.Where(gate => places.ContainsKey(gate.TargetMapId) && map.Id != MapCatalog.PirateFields)
            .Select(gate => (From: places[map.Id], To: places[gate.TargetMapId]))).ToList();
        var taken = Charts.Values.Select(chart => (At: chart.Star, Radius: 34f)).ToList();
        foreach (var map in planets)
        {
            taken.Add((places[map.Id], RadiusOf(map)));
            taken.Add((places[map.Id] + NameSides.GetValueOrDefault(map.Id, Vector2.Down) * (RadiusOf(map) + 18f), 16f));
        }
        float Free(Vector2 at) => Mathf.Min(taken.Min(other => other.At.DistanceTo(at) - other.Radius),
            links.Min(link => Geometry2D.GetClosestPointToSegment(at, link.From, link.To).DistanceTo(at)));

        foreach (var moon in MapCatalog.All.Where(map => map.IsMoon))
        {
            var planet = MapCatalog.Get(moon.Planet!.Value);
            var orbit = RadiusOf(planet) + 9f + 21f * (moon.Id % 10);
            var place = Enumerable.Range(0, 72).Select(i => Vector2.Right.Rotated(Mathf.Tau * i / 72f) * orbit)
                .MaxBy(offset => Mathf.Min(Mathf.Min(Free(places[planet.Id] + offset) - 9f,
                    Free(places[planet.Id] + offset + MoonNameOffset(offset)) - 16f), 30f));
            places[moon.Id] = places[planet.Id] + place;
            taken.Add((places[moon.Id], 9f));
            taken.Add((places[moon.Id] + MoonNameOffset(place), 18f));
        }
        return places;
    }

    /// <summary>
    /// Helion's systems lie at the top left, the shared one on the left with the pirates below it, Vanta's at the top
    /// right and Kestrel's below them; every exit planet faces the system it leads to.
    /// </summary>
    private static Dictionary<StarSystemDefinition, Chart> Layout()
    {
        // Angles of a faction's planets from the exit planet's, by orbit, and the side they are laid out to.
        static (float, float)[] Planets(float exit, int side) =>
            [(80f, exit + side * 180f), (130f, exit + side * 60f), (180f, exit - side * 60f), (235f, exit + side * 25f), (290f, exit)];
        var systems = StarSystemCatalog.All;
        return new Dictionary<StarSystemDefinition, Chart>
        {
            [systems[0]] = new(new Vector2(-660f, -640f), new Color("ffd98a"), Planets(55f, -1)),
            [systems[1]] = new(new Vector2(100f, -640f), new Color("ff9d5c"), Planets(125f, 1)),
            [systems[2]] = new(new Vector2(1510f, -400f), new Color("d9c2ff"), Planets(100f, 1)),
            [systems[3]] = new(new Vector2(760f, -400f), new Color("b58cff"), Planets(100f, 1)),
            [systems[4]] = new(new Vector2(1510f, 400f), new Color("e8fff4"), Planets(-100f, -1)),
            [systems[5]] = new(new Vector2(760f, 400f), new Color("8fd4ff"), Planets(-100f, -1)),
            [StarSystemCatalog.Crossing] = new(new Vector2(-330f, 0f), new Color("fff3d6"),
                [(80f, 15f), (130f, -60f), (180f, 185f), (230f, 95f), (280f, -105f), (330f, 0f)]),
            [StarSystemCatalog.Pirates] = new(new Vector2(-260f, 690f), new Color("ff5a45"),
                [(60f, 180f), (100f, 48f), (140f, 102f), (180f, -85f), (220f, 190f), (265f, -40f)]),
        };
    }
}
