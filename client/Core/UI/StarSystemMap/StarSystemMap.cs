using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Dev;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star chart (in the <see cref="StarSystemWindow"/>), drawn after EVE Online's: two pictures of the systems of
/// <see cref="StarSystemCatalog"/> that melt into each other as it zooms (<see cref="_detail"/>).
/// <para>From afar only the stars show, as dots of a fixed size with their names, joined by the links between systems;
/// the current system's star is ringed in green. The stars lie many systems apart (<see cref="Spread"/>), so a star stays a
/// dot until the view is near; then its planets come out of it, the outer ones first, as moons do from a planet.</para>
/// <para>Up close only one system shows (<see cref="_focus"/>), nothing of the others nor of the way to them. It is seen
/// from above at a slant (<see cref="Project"/>) and all to one scale, as real systems are (<see cref="Layout"/>, <see cref="StarSystemBodies"/>;
/// a bar in the corner gives the measure): a planet is tens of thousands of times smaller than its orbit. So from the whole
/// system it is a glowing point and its moons cannot be told from it; zooming in, the moons come out around it, and from
/// very near it is a globe lit by the star, in its true size; so are the moons and the star itself. No lines
/// join the planets: within a system a ship warps anywhere. Bases carry
/// the hangar mark, the current map is ringed in green and hovering a map tells what it is.</para>
/// <para>It opens on the system the player is in. The wheel zooms around the pointer, dragging (any button) moves the
/// chart, and the buttons in the corner do the same for touch. Up close there is mostly nothing, so zooming in goes to
/// the body nearest the pointer (<see cref="AimAt"/>). Pressing a star, a planet or a moon flies to it: to a planet with
/// moons first so that all of them show, pressed again close up.</para>
/// <para>While <see cref="Picking"/> (the window's warp button), a press on a map other than the current one (released
/// without dragging) selects it (<see cref="Selected"/>, ringed in amber; <see cref="SelectionChanged"/>).</para>
/// </summary>
[GlobalClass]
public partial class StarSystemMap : Control
{
    /// <summary>Where a system's star is in the galaxy and, from the innermost planet outward, each orbit's radius
    /// in AU (the Earth's is 1) and the planet's angle on it (degrees, clockwise from the right).</summary>
    private sealed record Chart(Vector2 Star, Color Light, (float Au, float Angle)[] Planets)
    {
        /// <summary>Layout units to an AU: every system is drawn as wide as the others, whatever its size.</summary>
        public double UnitsPerAu => SystemRadius / Planets[^1].Au;

        public double UnitsPerKm => UnitsPerAu / StarSystemBodies.KmPerAu;
    }

    /// <summary>The outermost orbit of every system, in layout units; everything in it is to the same scale.</summary>
    private const float SystemRadius = 290f;
    /// <summary>How many times farther apart the stars are than the places in <see cref="Layout"/>, which are on the scale of
    /// a chart where a system would nearly touch the next one.</summary>
    private const float Spread = 20f;
    /// <summary>The slant the systems are seen at: the height of a circle to its width, and how far its long side is turned.</summary>
    private const float Slant = 0.46f, Roll = -0.13f;
    /// <summary>Room for a whole system with its names.</summary>
    private static readonly Vector2 SystemFrame = new(SystemRadius * 2f + 90f, SystemRadius * 2f * Slant + 110f);
    /// <summary>The least radius a star is drawn with in its system, in pixels.</summary>
    private const float StarPixels = 9.5f;
    /// <summary>A star's radius on the chart of stars, in pixels at any zoom.</summary>
    private const float StarDot = 2.5f;
    /// <summary>The core of the point a planet or a moon is from afar, in pixels.</summary>
    private const float PlanetPoint = 2.9f, MoonPoint = 1.9f;
    /// <summary>The outermost orbit's radius in pixels at which a system begins to come out of its star.</summary>
    private const float SystemFrom = 22f;
    /// <summary>Shares of the view that shows all of a system: from the first on the stars around are gone, from the second
    /// on the view is within the system.</summary>
    private const float StarsGoneZoom = 0.3f, WholeSystemZoom = 0.88f;
    /// <summary>An orbit's radius in pixels at which it begins to show and is in full view, in a window that shows a whole
    /// system at one pixel to a layout unit.</summary>
    private const float OrbitFrom = 7f, OrbitWhole = 14f;
    /// <summary>From this detail on the pointer finds maps, below it systems.</summary>
    private const float MapDetail = 0.5f;
    /// <summary>The distance in pixels between a planet and a moon at which the moon begins to show, and at which it is in
    /// full view.</summary>
    private const float MoonsFrom = 16f, MoonsWhole = 34f;
    /// <summary>A body's radius as a share of the window's lesser side after flying to it, and the most it can be zoomed to.</summary>
    private const float CloseUp = 0.24f, Closest = 0.42f;
    /// <summary>One turn of the wheel: between the stars and a system, around the whole system, and in the wide emptiness
    /// closer in.</summary>
    private const double StarZoomStep = 1.5, ZoomStep = 1.25, DeepZoomStep = 2;
    /// <summary>From this many times closer than the whole system on, zooming in always goes to a body.</summary>
    private const double DeepZoom = 5;
    /// <summary>How long the view takes to a new zoom, and to another place at least and at most.</summary>
    private const float ZoomSeconds = 0.22f, FlySeconds = 0.7f, LongestFlySeconds = 2f;
    /// <summary>What <see cref="_aim"/> is while it is the star.</summary>
    private const int TheStar = -1;
    private static readonly System.Globalization.CultureInfo Turkish = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Color PirateColor = new(0.94f, 0.34f, 0.29f);
    private static readonly Color SharedColor = new(0.74f, 0.74f, 0.75f);
    private static readonly Color HereColor = new(0.4f, 1f, 0.55f);
    private static readonly Color SelectedColor = new(1f, 0.75f, 0.25f);
    private static readonly Color OrbitColor = new(0.72f, 0.78f, 0.88f);
    private static readonly Color Background = new(0.008f, 0.012f, 0.024f, 0.96f);

    /// <summary>The links between the real systems, once a pair.</summary>
    private static readonly List<(StarSystemDefinition From, StarSystemDefinition To)> RealLinks = MapCatalog.All
        .SelectMany(map => (map.Portal?.Exits ?? []).Where(exit => map.Id < exit)
            .Select(exit => (StarSystemCatalog.Of(map.Id), StarSystemCatalog.Of(exit)))).ToList();

    /// <summary>Made-up systems to see the chart crowded, by their planet (docs/TEST-NOTLARI.md).</summary>
    private static readonly Dictionary<int, TestStarSystem> Tests = MakeTests();

    /// <summary>Every map on the chart.</summary>
    private static readonly List<MapDefinition> Maps = [.. MapCatalog.All, .. Tests.Values.Select(test => test.Planet)];

    private static readonly Dictionary<StarSystemDefinition, Chart> Charts = Tests.Values.Aggregate(Layout(), (charts, test) =>
    {
        charts[test.System] = new Chart(Spread * test.Place, test.Light, [(test.Au, test.Angle)]);
        return charts;
    });

    /// <summary>Where each map sits, in layout units (x right, y down).</summary>
    private static readonly Dictionary<int, ChartPoint> Places = Place();

    private static readonly Rect2 Galaxy = Charts.Values.Select(chart => new Rect2(chart.Star, Vector2.Zero))
        .Aggregate((a, b) => a.Merge(b)).Grow(230f * Spread);

    /// <summary>The links between systems, once a pair.</summary>
    private static readonly List<(StarSystemDefinition From, StarSystemDefinition To)> SystemLinks = [.. RealLinks, .. LinkTests()];

    /// <summary>The side of its star a system's name is on from afar: the first one no link leaves by.</summary>
    private static readonly Dictionary<StarSystemDefinition, Vector2> StarNameSides = Charts.Keys.ToDictionary(system => system, system =>
        new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right }.FirstOrDefault(side => NeighboursOf(system)
            .All(other => side.Dot((Charts[other].Star - Charts[system].Star).Normalized()) < 0.5f), Vector2.Up));

    private int _hovered;
    private StarSystemDefinition? _hoveredSystem;
    private int _shownMap;
    /// <summary>The system shown up close.</summary>
    private StarSystemDefinition _focus = StarSystemCatalog.All[0];
    /// <summary>The last system whose globes were asked for (<see cref="StarGlobe.Surface"/>).</summary>
    private StarSystemDefinition? _painted;
    /// <summary>Pixels per layout unit.</summary>
    private double _scale = 1;
    /// <summary>The layout point at the middle of the control.</summary>
    private ChartPoint _center = Galaxy.GetCenter();
    /// <summary>1 with the system in focus in full view and nothing else, 0 with only the stars and the links between
    /// them; in between they fade.</summary>
    private float _detail = 1f;
    /// <summary>The view is on its way between these two (<see cref="MoveTo"/>) while <see cref="_moved"/> is below 1.</summary>
    private (ChartPoint Center, double Scale) _from, _to;
    /// <summary>The way there when it is not simply in or out.</summary>
    private ChartFlight? _flight;
    private float _moved = 1f, _moveSeconds = ZoomSeconds;
    /// <summary>Where the pointer is on the chart, null while it is elsewhere.</summary>
    private Vector2? _pointer;
    /// <summary>What the view was last fitted to, until it is moved by hand; refitted when the window changes size.</summary>
    private (ChartPoint Center, double Width, double Height)? _fitted;
    /// <summary>The body the wheel is zooming in on (a map's id or <see cref="TheStar"/>, 0 none), and where the pointer
    /// was when it was chosen: it stays the same one until the pointer moves.</summary>
    private int _aim;
    /// <summary>The same among the stars: the system the wheel is zooming in on.</summary>
    private StarSystemDefinition? _aimedStar;
    private Vector2 _aimedFrom;
    private bool _dragging;
    private float _dragged;

    /// <summary>The selected map changed (only while <see cref="Picking"/>).</summary>
    public event System.Action? SelectionChanged;

    /// <summary>The map selected to go to (0 none).</summary>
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
        TextureFilter = TextureFilterEnum.LinearWithMipmaps; // the globes shrink a lot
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
        row.AddChild(CornerButton("Sistem", "Baktığın sistemin tamamını göster", () => FlyTo(_focus)));
        row.AddChild(CornerButton("Galaksi", "Yıldızları ve aralarındaki bağlantıları göster", () => ShowGalaxy()));
        row.AddChild(CornerButton("+", "Yakınlaştır (fare tekerleği)", () => ZoomAt(Size / 2f, true)));
        row.AddChild(CornerButton("−", "Uzaklaştır (fare tekerleği)", () => ZoomAt(Size / 2f, false)));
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
    private void ShowHere(float seconds = FlySeconds)
    {
        if (NetworkClient.Instance.CurrentMap is { } map) FlyTo(SystemOf(map.Id), seconds);
        else ShowGalaxy(seconds);
    }

    /// <summary>Shows a whole system. One system's picture never turns into another's: from up close in a different
    /// system the way starts among the stars, above the new one.</summary>
    private void FlyTo(StarSystemDefinition system, float seconds = FlySeconds)
    {
        if (system != _focus && _detail > 0f && seconds > 0f)
            SetView(Charts[system].Star, Math.Min(_scale, StarsOnlyScale));
        _focus = system;
        Fit(Charts[system].Star, SystemFrame.X, SystemFrame.Y, seconds);
    }

    private void ShowGalaxy(float seconds = FlySeconds) => Fit(Galaxy.GetCenter(), Galaxy.Size.X, Galaxy.Size.Y, seconds);

    /// <summary>Flies to a map of the system in focus: to a planet with its moons first, and from there, as to anything
    /// without moons, to the body itself.</summary>
    private void FlyTo(int mapId)
    {
        var map = MapOf(mapId);
        var moons = Maps.Where(moon => moon.Planet == mapId).ToList();
        if (moons.Count > 0)
        {
            var reach = moons.Max(MoonOrbit) * 2.3;
            if (_scale < FitScale(reach, reach * Slant) * 0.9)
            {
                Fit(Places[mapId], reach, reach * Slant);
                return;
            }
        }
        FlyClose(Places[mapId], RadiusOf(map));
    }

    /// <summary>Flies to a body so near that it is a globe in its true size.</summary>
    private void FlyClose(ChartPoint place, double radius) => Fit(place, radius / CloseUp, radius / CloseUp);

    /// <summary>Makes the view as large as shows all of an area.</summary>
    private void Fit(ChartPoint center, double width, double height, float seconds = FlySeconds)
    {
        _fitted = (center, width, height);
        ForgetAim();
        MoveTo(center, FitScale(width, height), seconds, true);
    }

    /// <summary>Takes the view there in <paramref name="seconds"/> (0 at once); longer if it is <paramref name="far"/>.</summary>
    private void MoveTo(ChartPoint center, double scale, float seconds, bool far = false)
    {
        _from = (_center, _scale);
        _to = (center, scale);
        _flight = null;
        if (far && seconds > 0f)
        {
            var flight = new ChartFlight(_center, Size.X / _scale, center, Size.X / scale);
            // To and from the galaxy it goes straight, out of a system and into it, and slower: the picture changes.
            var within = Math.Min(_scale, scale) > WholeSystemScale;
            seconds = Mathf.Clamp((float)flight.Length / (within ? 6f : 3f), seconds, LongestFlySeconds);
            if (within) _flight = flight;
        }
        _moveSeconds = seconds;
        _moved = seconds > 0f ? 0f : 1f;
        if (seconds <= 0f) SetView(center, scale);
    }

    private void SetView(ChartPoint center, double scale)
    {
        _center = center;
        _scale = scale;
        _detail = DetailAt(scale);
        QueueRedraw();
    }

    /// <summary>The next step of the view's way: quick at first, then slowing down; a flight starts slowly too.</summary>
    private void Move(float delta)
    {
        if (_moved >= 1f) return;
        _moved = Mathf.Min(1f, _moved + delta / _moveSeconds);
        if (_flight is { } flight)
        {
            var (center, width) = flight.At(Mathf.SmoothStep(0f, 1f, _moved));
            SetView(center, Size.X / width);
        }
        else
        {
            // A long way into or out of a system starts slowly too, so that the planets can be seen coming out.
            var way = _moveSeconds > FlySeconds ? Mathf.SmoothStep(0.0, 1.0, _moved) : 1.0 - Math.Pow(1.0 - _moved, 3);
            var scale = _moved >= 1f ? _to.Scale : _from.Scale * Math.Pow(_to.Scale / _from.Scale, way);
            var star = (ChartPoint)Charts[_focus].Star;
            var (before, after) = ((star - _from.Center) * _from.Scale, (star - _to.Center) * _to.Scale);
            if (Math.Min(_from.Scale, _to.Scale) < WholeSystemScale && Math.Max(before.Length, after.Length) < Size.Length())
            {
                // Between the stars and a system the star itself glides over the screen.
                SetView(star - before.Lerp(after, way) / scale, scale);
                if (_pointer is { } over) HoverAt(over);
                return;
            }
            // Moving the middle in step with 1 / scale keeps one point of the screen still: the one under the pointer.
            var (start, end) = (1 / _from.Scale, 1 / _to.Scale);
            if (Math.Abs(end - start) > start * 0.01) way = (1 / scale - start) / (end - start);
            SetView(_from.Center.Lerp(_to.Center, way), scale);
        }
        if (_pointer is { } pointer) HoverAt(pointer);
    }

    /// <summary>How much of the systems shows at a zoom, for the window's size.</summary>
    private float DetailAt(double scale)
    {
        var none = StarsOnlyScale;
        var whole = Math.Max(none * 2, FitScale(SystemFrame.X, SystemFrame.Y) * StarsGoneZoom);
        return Mathf.SmoothStep(0f, 1f, (float)Math.Clamp(Math.Log(scale / none) / Math.Log(whole / none), 0, 1));
    }

    private double FitScale(double width, double height) => Math.Max(Math.Min(Size.X / width, Size.Y / height), 0.0001);

    /// <summary>The zoom up to which a system is no more than its star.</summary>
    private static double StarsOnlyScale => SystemFrom / SystemRadius;

    private double GalaxyScale => FitScale(Galaxy.Size.X, Galaxy.Size.Y);

    /// <summary>The zoom from which the view is within the system in focus.</summary>
    private double WholeSystemScale => FitScale(SystemFrame.X, SystemFrame.Y) * WholeSystemZoom;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        Move((float)delta);
        if (StarGlobe.Collect()) QueueRedraw();
        var here = NetworkClient.Instance.CurrentMap?.Id ?? 0;
        if (here == _shownMap) return;
        // Follow the player into another system, unless the chart was moved by hand.
        var moved = here != 0 && (_shownMap == 0 || SystemOf(here) != SystemOf(_shownMap));
        _shownMap = here;
        if (Selected == here) Select(0); // arrived there
        if (moved && _fitted is not null) ShowHere();
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationResized) return;
        if (_fitted is { } area) Fit(area.Center, area.Width, area.Height, 0f);
        else MoveTo(_center, _scale, 0f);
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } wheel:
                ZoomAt(wheel.Position, true);
                AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } wheel:
                ZoomAt(wheel.Position, false);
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

    /// <summary>A press flies to what is under it (from the star, close up, back to the whole system); while picking, it
    /// selects the map as well.</summary>
    private void Press(Vector2 at)
    {
        if (SystemAt(at) is { } system)
        {
            if (_detail < MapDetail || StarSize > StarPixels * 3f) FlyTo(system);
            else FlyClose(Charts[system].Star, StarRadius);
        }
        else if (MapAt(at) is var map and not 0)
        {
            if (_picking && map != _shownMap && !Tests.ContainsKey(map)) Select(map);
            FlyTo(map);
        }
    }

    private void MoveBy(Vector2 pixels)
    {
        _fitted = null;
        ForgetAim();
        MoveTo(ClampCenter(_center - (ChartPoint)pixels / _scale, _detail), _scale, 0f);
    }

    private void HoverAt(Vector2? point)
    {
        _pointer = point;
        var map = point is { } at ? MapAt(at) : 0;
        var system = point is { } place ? SystemAt(place) : null;
        if (map == _hovered && system == _hoveredSystem) return;
        _hovered = map;
        _hoveredSystem = system;
        TooltipText = map != 0 ? Describe(MapOf(map)) : system is not null ? Describe(system) : "";
        UpdateCursor();
        QueueRedraw();
    }

    /// <summary>Dragging shows the hand that grabs; the pointing hand is over anything that can be pressed.</summary>
    private void UpdateCursor() =>
        MouseDefaultCursorShape = _dragging ? CursorShape.Drag
            : _hoveredSystem is not null || _hovered != 0 ? CursorShape.PointingHand
            : CursorShape.Arrow;

    /// <summary>Zooms a step in (<paramref name="closer"/>) or out, keeping the layout point under <paramref name="at"/> in
    /// place, or drawing the body aimed at to the middle (<see cref="AimAt"/>). Turning the wheel on while the view still
    /// moves adds up. Between the two pictures the star is drawn along the screen: zooming in, the one nearest the pointer to
    /// the middle; zooming out, the system's own to its place among the others.</summary>
    private void ZoomAt(Vector2 at, bool closer)
    {
        _fitted = null;
        var (center, scale) = _moved < 1f ? _to : (_center, _scale);
        var whole = WholeSystemScale;
        if (!closer) ForgetAim();
        if (closer ? scale < whole * 0.99 : scale <= whole)
        {
            if (closer) AimAtStar(at);
            ZoomByStar(center, scale, closer);
            return;
        }
        var step = scale > whole * (closer ? 2 : 2.5) ? DeepZoomStep : ZoomStep;
        if (closer && AimAt(at, scale) is var (place, radius))
        {
            var next = Math.Max(scale, Math.Min(scale * step, Math.Min(Size.X, Size.Y) * Closest / radius));
            // As much nearer to the middle as the view is closer.
            var offset = (place - center) * scale * Math.Pow(scale / next, 0.8);
            MoveTo(place - offset / next, next, ZoomSeconds);
            return;
        }
        scale = closer ? scale * step : scale / step;
        center = ToLayout(at) - (ChartPoint)(at - Size / 2f) / scale;
        if (!closer)
            center = center.Lerp(Charts[_focus].Star, Math.Pow(Math.Clamp(1 - Math.Log(scale / whole) / Math.Log(10), 0, 1), 2));
        MoveTo(ClampCenter(center, DetailAt(scale)), scale, ZoomSeconds);
    }

    /// <summary>A step between the whole galaxy and a whole system, reckoned by where the star in focus is on the screen.</summary>
    private void ZoomByStar(ChartPoint center, double scale, bool closer)
    {
        var star = (ChartPoint)Charts[_focus].Star;
        var offset = (star - center) * scale;
        if (closer)
        {
            var whole = FitScale(SystemFrame.X, SystemFrame.Y);
            var next = Math.Min(scale * StarZoomStep, whole);
            offset = next < whole ? offset * (scale / next) : default;
            MoveTo(star - offset / next, next, ZoomSeconds);
            return;
        }
        var galaxy = GalaxyScale;
        var wider = Math.Max(scale / StarZoomStep, galaxy * 0.8);
        // Once only stars show, it goes evenly to where it is in the picture of the whole galaxy.
        var from = Math.Min(scale, StarsOnlyScale);
        if (wider >= from) offset *= 0.6;
        else
        {
            var way = from <= galaxy ? 1 : Math.Clamp(Math.Log(from / wider) / Math.Log(from / galaxy), 0, 1);
            offset = offset.Lerp((star - Galaxy.GetCenter()) * Math.Min(wider, galaxy), way);
        }
        MoveTo(star - offset / wider, wider, ZoomSeconds);
    }

    /// <summary>While only stars show, puts the one nearest the pointer in focus; it stays the same until the pointer moves.</summary>
    private void AimAtStar(Vector2 at)
    {
        if (_detail > 0f || _aimedStar is not null && at.DistanceTo(_aimedFrom) <= 12f) return;
        _aimedFrom = at;
        _focus = _aimedStar = NearestSystem(ToLayout(at));
    }

    private void ForgetAim() => (_aim, _aimedStar) = (0, null);

    /// <summary>What zooming in at <paramref name="at"/> goes to: a body near the pointer or, deep in the emptiness of a
    /// system, the nearest one however far; null for no more than the place itself.</summary>
    private (ChartPoint Place, double Radius)? AimAt(Vector2 at, double scale)
    {
        if (_aim == 0 || at.DistanceTo(_aimedFrom) > 12f)
        {
            _aimedFrom = at;
            _aim = TheStar;
            var best = ToScreen(Charts[_focus].Star).DistanceTo(at) - StarSize;
            foreach (var map in MapsInView())
            {
                var distance = ToScreen(Places[map.Id]).DistanceTo(at) - BodySize(map);
                if (distance < best) (_aim, best) = (map.Id, distance);
            }
            if (best > 30f && scale < WholeSystemScale * DeepZoom) _aim = 0;
        }
        return _aim switch
        {
            0 => null,
            TheStar => (Charts[_focus].Star, StarRadius),
            _ => (Places[_aim], RadiusOf(MapOf(_aim))),
        };
    }

    /// <summary>Keeps the middle of the view within the galaxy, up close within the system in focus.</summary>
    private ChartPoint ClampCenter(ChartPoint center, float detail)
    {
        var from = Galaxy.Position.Lerp(Charts[_focus].Star - SystemFrame / 2f, detail);
        var to = Galaxy.End.Lerp(Charts[_focus].Star + SystemFrame / 2f, detail);
        return new ChartPoint(Math.Clamp(center.X, from.X, to.X), Math.Clamp(center.Y, from.Y, to.Y));
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Background);
        DrawDust();
        var font = GetThemeDefaultFont();
        if (_detail < 1f) DrawStars(font);
        if (_detail > 0f) DrawSystem(font);
    }

    /// <summary>A few faint specks far behind everything, the same ones at every size.</summary>
    private void DrawDust()
    {
        for (var i = 1; i <= 150; i++)
        {
            var at = new Vector2(Mathf.PosMod(i * 0.754877f, 1f), Mathf.PosMod(i * 0.569840f, 1f)) * Size;
            DrawRect(new Rect2(at, Vector2.One), Colors.White with { A = 0.05f + 0.2f * Mathf.PosMod(i * 0.618f, 1f) });
        }
    }

    /// <summary>The picture from afar: the stars and the links between them.</summary>
    private void DrawStars(Font font)
    {
        var shown = Mathf.Clamp(1f - _detail * 1.5f, 0f, 1f);
        if (shown <= 0f) return;
        foreach (var (from, to) in SystemLinks)
        {
            var (a, b) = (ToScreen(Charts[from].Star), ToScreen(Charts[to].Star));
            var gap = (b - a).Normalized() * (StarDot + 8f);
            var color = to == StarSystemCatalog.Pirates || from == StarSystemCatalog.Pirates ? PirateColor : ColorOf(from);
            DrawLine(a + gap, b - gap, color with { A = 0.7f * shown }, 1.5f, true);
        }
        foreach (var (system, chart) in Charts)
        {
            var star = ToScreen(chart.Star);
            if (system != _focus || _detail <= 0f) DrawStar(star, StarDot, chart.Light, shown);
            if (system == _hoveredSystem) DrawArc(star, StarDot + 9f, 0f, Mathf.Tau, 48, Colors.White with { A = shown }, 1.5f, true);
            if (_shownMap != 0 && system == SystemOf(_shownMap))
                DrawArc(star, StarDot + 5f, 0f, Mathf.Tau, 48, HereColor with { A = shown }, 2f, true);
        }
        // Names that would lie on another's wait until the stars are farther apart; the one under the pointer comes first.
        var names = new List<Rect2>();
        foreach (var system in Charts.Keys.OrderBy(system => system == _hoveredSystem ? 0 : 1))
        {
            var star = ToScreen(Charts[system].Star);
            if (!new Rect2(Vector2.Zero, Size).Grow(100f).HasPoint(star)) continue;
            var size = new Vector2(font.GetStringSize(system.Name, HorizontalAlignment.Left, -1, 15).X, 18f);
            var at = star + StarNameSides[system] * new Vector2(StarDot + 12f + size.X / 2f, StarDot + 18f);
            var area = new Rect2(at - size / 2f, size);
            if (names.Any(other => other.Intersects(area.Grow(3f)))) continue;
            if (Tests.ContainsKey(system.ExitPlanet) && system != _hoveredSystem
                && Charts.Values.Any(other => area.Grow(StarDot).HasPoint(ToScreen(other.Star)))) continue;
            names.Add(area);
            DrawText(font, system.Name, at, 15, ColorOf(system) with { A = shown });
        }
    }

    /// <summary>The picture up close: the system in focus, alone.</summary>
    private void DrawSystem(Font font)
    {
        var chart = Charts[_focus];
        var star = ToScreen(chart.Star);
        if (_painted != _focus)
        {
            // Ready before anyone comes near them.
            _painted = _focus;
            foreach (var map in Maps.Where(map => SystemOf(map.Id) == _focus))
                StarGlobe.Surface(map.Id, LookOf(map).Kind, LookOf(map).Color);
        }
        foreach (var (au, angle) in chart.Planets)
            DrawOrbit(chart.Star, au * chart.UnitsPerAu, angle, OrbitColor, OrbitShown(au * chart.UnitsPerAu));
        DrawStar(star, StarSize, chart.Light, Mathf.Lerp(1f, 1.7f, _detail));
        // The names wait until there is room for them.
        var names = Mathf.Clamp((float)(_scale / WholeSystemScale - 0.45) / 0.35f, 0f, 1f);
        foreach (var id in _focus.Planets)
        {
            var planet = MapOf(id);
            var moons = Maps.Where(map => map.Planet == id && MoonShown(map) > 0f).ToList();
            foreach (var moon in moons) DrawOrbit(Places[id], MoonOrbit(moon), MoonAngle(moon.Id), OrbitColor, MoonShown(moon) * 0.8f);
            var shown = PlanetShown(planet);
            DrawBody(planet, shown);
            foreach (var moon in moons) DrawBody(moon, MoonShown(moon));
            DrawName(font, planet, shown * names);
            foreach (var moon in moons) DrawName(font, moon, MoonShown(moon) * Mathf.Clamp((float)(MoonOrbit(moon) * _scale - 30) / 14f, 0f, 1f));
        }
        // The system's name, always in the corner.
        var named = Mathf.Clamp(_detail * 2f - 1f, 0f, 1f);
        var title = _focus.Name;
        var ruler = RulerOf(_focus);
        DrawString(font, new Vector2(12f, 28f), title, HorizontalAlignment.Left, -1, 20, ColorOf(_focus) with { A = named });
        DrawString(font, new Vector2(12f, 46f), ruler, HorizontalAlignment.Left, -1, 12, UiStyle.TextDim with { A = named });
        DrawMeasure(font, chart.UnitsPerKm * _scale, named);
    }

    /// <summary>A bar in the bottom left corner as long as the round distance written on it: in AU, near a planet in
    /// kilometres.</summary>
    private void DrawMeasure(Font font, double pixelsPerKm, float shown)
    {
        if (shown <= 0f) return;
        // The largest of 1, 2, 5, 10, 20... (or 0.5, 0.2, 0.1...) that fits.
        var most = 130 / pixelsPerKm;
        var unit = most >= 0.05 * StarSystemBodies.KmPerAu ? StarSystemBodies.KmPerAu : 1.0;
        var power = Math.Pow(10, Math.Floor(Math.Log10(most / unit)));
        var length = (most / unit / power) switch { >= 5 => 5, >= 2 => 2, _ => 1 } * power;
        var from = new Vector2(12f, Size.Y - 14f);
        var to = from + new Vector2((float)(length * unit * pixelsPerKm), 0f);
        var color = OrbitColor with { A = 0.7f * shown };
        DrawLine(from, to, color, 1f);
        foreach (var end in new[] { from, to }) DrawLine(end - new Vector2(0f, 4f), end + new Vector2(0f, 4f), color, 1f);
        DrawString(font, from - new Vector2(0f, 8f), unit > 1 ? AuText(length) : KmText(length), HorizontalAlignment.Left, -1, 12, color);
    }

    private static string AuText(double au) => au.ToString("0.###", Turkish) + " AU";

    private static string KmText(double km) =>
        km >= 1_000_000 ? (km / 1_000_000).ToString("0.##", Turkish) + " milyon km" : km.ToString("#,0", Turkish) + " km";

    /// <summary>The star in focus in pixels: a dot from afar, never small in its system, its true size from near.</summary>
    private float StarSize => Mathf.Lerp(StarDot, Mathf.Max(StarPixels, (float)(StarRadius * _scale)), _detail);

    /// <summary>The true radius of the star in focus.</summary>
    private double StarRadius => KmRadiusOf(_focus) * Charts[_focus].UnitsPerKm;

    /// <summary>A burning disc in its glow, close up with its surface; <paramref name="strength"/> above 1 spreads the glow.</summary>
    private void DrawStar(Vector2 at, float radius, Color light, float strength)
    {
        if (!new Rect2(Vector2.Zero, Size).Grow(radius + 400f).HasPoint(at)) return;
        var alpha = Mathf.Min(strength, 1f);
        var spread = Mathf.Max(strength, 1f);
        // Up close the glow does not grow with the star, or it would fill the view.
        var glow = Mathf.Min(radius * 4f, radius + 60f) * spread;
        DrawGlow(at, new Vector2(glow, glow) * 1.5f, light with { A = 0.35f * alpha });
        DrawGlow(at, new Vector2(glow, glow), light with { A = 0.8f * alpha });
        if (spread > 1f) DrawGlow(at, new Vector2(glow * 2.6f, 3f), light.Lightened(0.4f) with { A = 0.5f * (spread - 1f) });
        DrawCircle(at, radius, light.Lightened(0.35f) with { A = alpha }, antialiased: true);
        var near = Mathf.Clamp(radius / StarPixels - 1.2f, 0f, 1f);
        var surface = near > 0f ? StarGlobe.Surface(TheStar - Charts.Keys.TakeWhile(system => system != _focus).Count(), StarSurface.Star, light) : null;
        if (surface is null) near = 0f;
        else DrawTextureRect(surface, new Rect2(at - new Vector2(radius, radius), new Vector2(radius, radius) * 2f), false, Colors.White with { A = near * alpha });
        DrawGlow(at, new Vector2(radius, radius) * 1.25f, Colors.White with { A = alpha * (1f - 0.8f * near) });
    }

    private void DrawGlow(Vector2 at, Vector2 reach, Color color) =>
        DrawTextureRect(StarGlobe.Glow, new Rect2(at - reach, reach * 2f), false, color);

    /// <summary>An orbit, brightest at its planet and fading along the way the planet has come.</summary>
    /// <para>Close up only the stretch that passes the view is drawn, or its bends would show.</para>
    private void DrawOrbit(ChartPoint around, double orbit, double angle, Color color, float shown)
    {
        var radius = orbit * _scale;
        var window = Size.Length();
        var middle = (_center - around) * _scale;
        if (middle.Length > radius + window || middle.Length < radius * Slant - window) return;
        var near = radius > window * 3;
        var steps = near ? 320 : 160;
        // The angle under the middle of the view.
        var flat = middle.Rotated(-Roll);
        var here = Mathf.RadToDeg(Math.Atan2(flat.Y / Slant, flat.X));
        var reach = Math.Min(180, Mathf.RadToDeg(window * 5 / radius));
        var points = new Vector2[steps + 1];
        var colors = new Color[steps + 1];
        for (var i = 0; i <= steps; i++)
        {
            var way = i / (double)steps;
            var back = way * way * (3 - 2 * way); // closer together at the planet, where it is seen from near
            var at = near ? here + reach * (1 - 2 * way) : angle - back * 360;
            if (near) back = Mathf.PosMod(angle - at, 360) is var gone && gone > 359.9999 ? 0 : gone / 360;
            points[i] = ToScreen(around + Project(orbit, at));
            colors[i] = color with { A = Mathf.Lerp(0.5f, 0.14f, Mathf.Sqrt((float)back)) * shown };
        }
        DrawPolylineColors(points, colors, 1.2f, true);
    }

    /// <summary>A planet or a moon in pixels: its true size, but never less than the point it is from afar.</summary>
    private float BodySize(MapDefinition map) => Mathf.Max((float)(RadiusOf(map) * _scale), map.IsMoon ? MoonPoint : PlanetPoint);

    /// <summary>A planet or a moon: a glowing point from afar that turns into a globe lit by the star as it grows; with
    /// its marks (current, selected, under the pointer).</summary>
    private void DrawBody(MapDefinition map, float shown)
    {
        var at = ToScreen(Places[map.Id]);
        var size = (float)(RadiusOf(map) * _scale);
        var point = map.IsMoon ? MoonPoint : PlanetPoint;
        var globe = Mathf.Clamp((size - point) / (point * 1.4f), 0f, 1f);
        var (kind, surface, ring) = LookOf(map);
        var radius = BodySize(map);
        if (!new Rect2(Vector2.Zero, Size).Grow(radius * 3f + 40f).HasPoint(at)) return;
        if (globe > 0f)
        {
            var toStar = (ToScreen(Charts[_focus].Star) - at).Angle();
            var disc = new Rect2(-radius, -radius, radius * 2f, radius * 2f);
            if (ring is { } behind) DrawRing(at, radius, behind with { A = 0.75f * globe * shown }, Mathf.Pi);
            if (StarGlobe.Surface(map.Id, kind, surface) is { } picture)
                DrawTextureRect(picture, new Rect2(at + disc.Position, disc.Size), false, Colors.White with { A = globe * shown });
            else DrawCircle(at, radius, surface with { A = globe * shown }, antialiased: true);
            // The night's picture has its light on the left.
            DrawSetTransform(at, toStar - Mathf.Pi);
            DrawTextureRect(StarGlobe.Night, disc, false, Colors.White with { A = globe * shown });
            DrawSetTransform(Vector2.Zero);
            if (ring is { } front) DrawRing(at, radius, front with { A = 0.9f * globe * shown }, 0f);
        }
        if (globe < 1f)
        {
            // The dark surfaces shine too: only their colour shows, pale.
            var light = Color.FromHsv(surface.H, Mathf.Min(surface.S, 0.62f), 1f);
            var left = (1f - globe) * shown;
            var reach = point * (map.IsMoon ? 4f : 5.5f);
            DrawGlow(at, new Vector2(reach, reach), light with { A = 0.75f * left });
            if (!map.IsMoon)
            {
                DrawGlow(at, new Vector2(reach * 1.35f, 1.2f), light with { A = 0.7f * left });
                DrawGlow(at, new Vector2(1.2f, reach * 1.35f), light with { A = 0.7f * left });
            }
            DrawCircle(at, point, light.Lightened(0.55f) with { A = left }, antialiased: true);
        }
        void Mark(Color color, float gap) => DrawArc(at, radius + gap, 0f, Mathf.Tau, 64, color with { A = shown }, 1.8f, true);
        var gap = ring is not null && globe > 0f ? radius * globe * 1.1f + 6f : 6f;
        if (map.Id == _hovered) Mark(Colors.White, gap + 3f);
        if (Marks(map, Selected)) Mark(SelectedColor, gap + 3f);
        if (Marks(map, _shownMap)) Mark(HereColor, gap);
    }

    /// <summary>Whether a mark for <paramref name="marked"/> goes on this map: on a moon's planet while the moon is hidden.</summary>
    private bool Marks(MapDefinition map, int marked) =>
        marked != 0 && (map.Id == marked || !map.IsMoon && PlanetOf(marked) == map.Id && MoonShown(MapOf(marked)) < 0.5f);

    /// <summary>Half of a planet's ring: the near one from 0, the far one from half a turn.</summary>
    private void DrawRing(Vector2 at, float radius, Color color, float from)
    {
        foreach (var (reach, width) in new[] { (1.55f, 0.2f), (1.86f, 0.28f) })
            DrawPolyline(Enumerable.Range(0, 33).Select(i => from + Mathf.Pi * i / 32f)
                .Select(t => at + new Vector2(Mathf.Cos(t), Mathf.Sin(t) * 0.3f).Rotated(-0.35f) * reach * radius).ToArray(),
                color with { A = color.A * (reach > 1.7f ? 0.6f : 1f) }, Mathf.Max(1f, radius * width * 0.6f), true);
    }

    private void DrawName(Font font, MapDefinition map, float shown)
    {
        var at = ToScreen(Places[map.Id]);
        var here = Marks(map, _shownMap);
        var size = map.IsMoon ? 12 : 14;
        // Beside the planets nearest the star, whose names would lie on it, and below the others.
        var outward = (Places[map.Id] - Charts[_focus].Star) * _scale;
        var side = !map.IsMoon && Math.Abs(outward.Y) < 34 && Math.Abs(outward.X) < 150
            ? new Vector2(Math.Sign(outward.X), 0f)
            : map.Planet is { } planet && Places[map.Id].Y < Places[planet].Y ? Vector2.Up : Vector2.Down;
        var text = font.GetStringSize(map.Name, HorizontalAlignment.Left, -1, size).X;
        var icon = map.HasStation ? UiStyle.Icon("Hangar") : null;
        var width = text + (icon is null ? 0f : size + 4f);
        var middle = at + side * new Vector2(BodySize(map) + 12f + width / 2f, BodySize(map) + 11f + size * 0.6f);
        DrawText(font, map.Name, middle - new Vector2((width - text) / 2f, 0f), size, (here ? HereColor : Colors.White) with { A = (map.IsMoon ? 0.8f : 0.95f) * shown });
        if (icon is not null)
            DrawTextureRect(icon, new Rect2(middle + new Vector2(width / 2f - size, -size / 2f), new Vector2(size, size)), false,
                ColorOf(_focus).Lightened(0.3f) with { A = shown });
    }

    /// <summary>Outlined text centred on <paramref name="at"/>.</summary>
    private void DrawText(Font font, string text, Vector2 at, int size, Color color)
    {
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var start = at + new Vector2(-width / 2f, size * 0.36f);
        DrawStringOutline(font, start, text, HorizontalAlignment.Left, -1, size, 5, Background with { A = Background.A * color.A });
        DrawString(font, start, text, HorizontalAlignment.Left, -1, size, color);
    }

    /// <summary>A body's true radius.</summary>
    private static double RadiusOf(MapDefinition map) => KmRadiusOf(map) * Charts[SystemOf(map.Id)].UnitsPerKm;

    /// <summary>The planet a map is or circles.</summary>
    private static int PlanetOf(int mapId) => MapOf(mapId).Planet ?? mapId;

    /// <summary>How far a moon circles from its planet.</summary>
    private static double MoonOrbit(MapDefinition moon) => StarSystemBodies.OrbitOf(moon) * Charts[SystemOf(moon.Id)].UnitsPerKm;

    /// <summary>Where a moon is on its orbit, in degrees: a planet's moons lie well apart.</summary>
    private static float MoonAngle(int moonId) => moonId / 10 * 67f + moonId % 10 * 137.5f;

    /// <summary>How much shows of an orbit around the star in focus: nothing while it cannot be told from the star.</summary>
    private float OrbitShown(double radius) =>
        Mathf.Clamp(((float)(radius * _scale / FitScale(SystemFrame.X, SystemFrame.Y)) - OrbitFrom) / (OrbitWhole - OrbitFrom), 0f, 1f) * _detail;

    /// <summary>How much of a planet of the system in focus shows.</summary>
    private float PlanetShown(MapDefinition planet)
    {
        var chart = Charts[_focus];
        return OrbitShown(chart.Planets[_focus.OrbitOf(planet.Id) - 1].Au * chart.UnitsPerAu);
    }

    /// <summary>How much of a map shows: nothing of a moon while it cannot be told from its planet.</summary>
    private float MoonShown(MapDefinition map) => !map.IsMoon ? PlanetShown(map)
        : Mathf.Clamp(((float)(MoonOrbit(map) * _scale) - MoonsFrom) / (MoonsWhole - MoonsFrom), 0f, 1f) * _detail;

    /// <summary>The maps of the system in focus that can be told apart at this zoom.</summary>
    private IEnumerable<MapDefinition> MapsInView() =>
        Maps.Where(map => SystemOf(map.Id) == _focus && MoonShown(map) >= 0.5f);

    /// <summary>The system around <paramref name="point"/> while the chart shows stars; up close, the one in focus if the
    /// point is on its star.</summary>
    private StarSystemDefinition? SystemAt(Vector2 point)
    {
        if (_detail >= MapDetail)
            return ToScreen(Charts[_focus].Star).DistanceTo(point) <= StarSize + 2f && MapAt(point) == 0 ? _focus : null;
        var nearest = NearestSystem(ToLayout(point));
        return ToScreen(Charts[nearest].Star).DistanceTo(point) <= 60f ? nearest : null;
    }

    private static StarSystemDefinition NearestSystem(ChartPoint place) => Charts.MinBy(pair => pair.Value.Star.DistanceTo(place.ToVector())).Key;

    /// <summary>The map in focus under <paramref name="point"/>, or 0; none while the stars show.</summary>
    private int MapAt(Vector2 point)
    {
        if (_detail < MapDetail) return 0;
        var (nearest, best) = (0, 10f);
        foreach (var map in MapsInView())
        {
            var distance = ToScreen(Places[map.Id]).DistanceTo(point) - BodySize(map);
            if (distance <= best) (nearest, best) = (map.Id, distance);
        }
        return nearest;
    }

    private Vector2 ToScreen(ChartPoint place) => Size / 2f + ((place - _center) * _scale).ToVector();

    private ChartPoint ToLayout(Vector2 screen) => _center + (ChartPoint)(screen - Size / 2f) / _scale;

    private static Color ColorOf(StarSystemDefinition system) => system.Owner switch
    {
        Faction.Helion => new Color(1f, 0.72f, 0.3f),
        Faction.Vanta => new Color(0.72f, 0.48f, 1f),
        Faction.Kestrel => new Color(0.35f, 0.9f, 0.8f),
        _ => system == StarSystemCatalog.Pirates ? PirateColor : SharedColor,
    };

    /// <summary>What a body is covered with, its colour, and that of its ring if it has one.</summary>
    private static (StarSurface Kind, Color Color, Color? Ring) LookOf(MapDefinition map)
    {
        if (map.IsMoon)
            return (map.Pirate ? StarSurface.Ice : StarSurface.Rock, map.MoonJob == MoonJob.Hunting ? new Color("b06a4c") : map.Pirate ? new Color("9a6fd0") : new Color("a9adb8"), null);
        if (map.Owner is not null)
            return MapCatalog.NumberOf(map.Id) switch
            {
                1 => (StarSurface.Earth, new Color("2f6fb8"), null), // earthlike
                2 => (StarSurface.Rock, new Color("b8512f"), null), // red desert
                3 => (StarSurface.Gas, new Color("d3a56e"), null), // gas giant
                4 => (StarSurface.Lava, new Color("6b4a3c"), null), // volcanic
                5 => (StarSurface.Gas, new Color("67c3d8"), null), // ice giant
                6 => (StarSurface.Ice, new Color("cfe2ec"), null), // ice
                7 => (StarSurface.Gas, new Color("cbb482"), new Color("e6cf9a")), // ringed
                8 => (StarSurface.Gas, new Color("5568b8"), null), // stormy gas giant
                9 => (StarSurface.Lava, new Color("d1502a"), null), // lava
                _ => (StarSurface.City, new Color("8a94a6"), null), // city lights, metal
            };
        if (Tests.TryGetValue(map.Id, out var test)) return (test.Surface, test.Color, test.Ring);
        return map.Id switch
        {
            MapCatalog.Crossing => (StarSurface.Rock, new Color("a08c67"), null),
            MapCatalog.MiningMap => (StarSurface.Rock, new Color("917a5f"), new Color("a8937c")),
            MapCatalog.RichMiningMap => (StarSurface.Rock, new Color("c79a48"), new Color("d8b45a")),
            MapCatalog.OuterCrossing => (StarSurface.Gas, new Color("6a74aa"), null),
            MapCatalog.UberMap => (StarSurface.Gas, new Color("c04bb0"), null),
            MapCatalog.DeepMap => (StarSurface.Rock, new Color("4a4b5c"), null),
            MapCatalog.PirateFields => (StarSurface.Ice, new Color("9a6fd0"), null),
            MapCatalog.PirateOutpost => (StarSurface.City, new Color("8a94a6"), null),
            _ => (StarSurface.Rock, new Color("a84a35"), null),
        };
    }

    private static string RulerOf(StarSystemDefinition system) =>
        system.Owner is { } owner ? Factions.Name(owner)
        : system == StarSystemCatalog.Pirates ? "Korsan bölgesi"
        : Tests.ContainsKey(system.ExitPlanet) ? "Test sistemi" : "Ortak bölge";

    private static MapDefinition MapOf(int mapId) => Tests.TryGetValue(mapId, out var test) ? test.Planet : MapCatalog.Get(mapId);

    private static StarSystemDefinition SystemOf(int mapId) => Tests.TryGetValue(mapId, out var test) ? test.System : StarSystemCatalog.Of(mapId);

    private static double KmRadiusOf(StarSystemDefinition system) =>
        Tests.TryGetValue(system.ExitPlanet, out var test) ? test.StarRadius : StarSystemBodies.RadiusOf(system);

    private static double KmRadiusOf(MapDefinition map) => Tests.TryGetValue(map.Id, out var test) ? test.PlanetRadius : StarSystemBodies.RadiusOf(map);

    private static Dictionary<int, TestStarSystem> MakeTests()
    {
        var real = Layout();
        var systems = real.Keys.ToList();
        return TestStarSystems.Create(real.Values.Select(chart => chart.Star / Spread).ToList(),
            RealLinks.Select(link => (systems.IndexOf(link.From), systems.IndexOf(link.To))).ToList()).ToDictionary(test => test.Planet.Id);
    }

    private static IEnumerable<(StarSystemDefinition From, StarSystemDefinition To)> LinkTests()
    {
        var systems = Charts.Keys.ToList();
        return TestStarSystems.Link(Charts.Values.Select(chart => chart.Star / Spread).ToList(),
            RealLinks.Select(link => (systems.IndexOf(link.From), systems.IndexOf(link.To))).ToList())
            .Select(link => (systems[link.From], systems[link.To]));
    }

    private static IEnumerable<StarSystemDefinition> NeighboursOf(StarSystemDefinition system) =>
        SystemLinks.Where(link => link.From == system).Select(link => link.To)
            .Concat(SystemLinks.Where(link => link.To == system).Select(link => link.From));

    /// <summary>What the tooltip says about a system.</summary>
    private static string Describe(StarSystemDefinition system)
    {
        var moons = Maps.Count(map => map.IsMoon && SystemOf(map.Id) == system);
        var lines = new List<string>
        {
            system.Name,
            RulerOf(system),
            $"{system.Planets.Count} gezegen, {moons} uydu",
            $"Yıldızının çapı {KmText(KmRadiusOf(system) * 2)}",
            "Komşuları: " + string.Join(", ", NeighboursOf(system).Select(other => other.Name)),
        };
        if (NetworkClient.Instance.CurrentMap is { } here && SystemOf(here.Id) == system) lines.Add("Buradasın");
        return string.Join("\n", lines);
    }

    /// <summary>What the tooltip says about a map.</summary>
    private static string Describe(MapDefinition map)
    {
        var system = SystemOf(map.Id);
        var lines = new List<string> { $"{map.Name} · {system.Name}" };
        lines.Add(RulerOf(system));
        lines.Add($"Çapı {KmText(KmRadiusOf(map) * 2)}");
        if (map.IsMoon) lines.Add($"Gezegenine uzaklığı {KmText(StarSystemBodies.OrbitOf(map))}");
        else lines.Add($"Yıldızına uzaklığı {AuText(Charts[system].Planets[system.OrbitOf(map.Id) - 1].Au)}");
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
        if (map.Portal is { } portal)
            lines.Add("Sistemin dış portalı: " + string.Join(", ", portal.Exits
                .Select(exit => $"{SystemOf(exit).Name} ({MapOf(exit).Name})")));
        if (!Tests.ContainsKey(map.Id)) lines.Add($"Kademe {map.Tier}");
        if (map.Id == NetworkClient.Instance.CurrentMap?.Id) lines.Add("Buradasın");
        return string.Join("\n", lines);
    }

    /// <summary>A place on an orbit as seen from the chart's slanted view, from the middle of the orbit.</summary>
    private static ChartPoint Project(double orbit, double degrees)
    {
        var (sin, cos) = Math.SinCos(Mathf.DegToRad(degrees));
        return new ChartPoint(cos * orbit, sin * orbit * Slant).Rotated(Roll);
    }

    private static Dictionary<int, ChartPoint> Place()
    {
        var places = new Dictionary<int, ChartPoint>();
        foreach (var (system, chart) in Charts)
            for (var i = 0; i < system.Planets.Count; i++)
                places[system.Planets[i]] = (ChartPoint)chart.Star + Project(chart.Planets[i].Au * chart.UnitsPerAu, chart.Planets[i].Angle);
        foreach (var moon in Maps.Where(map => map.IsMoon))
            places[moon.Id] = places[moon.Planet!.Value] + Project(MoonOrbit(moon), MoonAngle(moon.Id));
        return places;
    }

    /// <summary>
    /// Helion's systems lie at the top left, the shared one on the left with the pirates below it, Vanta's at the top
    /// right and Kestrel's below them. The orbits are as wide as real ones. Aurelia has those of the
    /// Earth, Mars, Jupiter, Saturn and Uranus; the others are like it, a little wider or narrower. The two innermost planets
    /// lie on opposite sides of the star, so that they and their names keep clear of each other.
    /// </summary>
    private static Dictionary<StarSystemDefinition, Chart> Layout()
    {
        var systems = StarSystemCatalog.All;
        return new Dictionary<StarSystemDefinition, Chart>
        {
            [systems[0]] = new(Spread * new Vector2(-660f, -640f), new Color("ffd98a"), [(1f, 190f), (1.52f, 345f), (5.2f, 118f), (9.58f, 232f), (19.2f, 38f)]),
            [systems[1]] = new(Spread * new Vector2(100f, -640f), new Color("ff9d5c"), [(0.8f, 10f), (1.3f, 170f), (4.6f, 295f), (8.4f, 62f), (15f, 205f)]),
            [systems[2]] = new(Spread * new Vector2(1510f, -400f), new Color("d9c2ff"), [(0.95f, 175f), (1.6f, 20f), (5.4f, 240f), (10.5f, 100f), (18.5f, 318f)]),
            [systems[3]] = new(Spread * new Vector2(760f, -400f), new Color("b58cff"), [(0.9f, 350f), (1.4f, 195f), (4.9f, 48f), (9.2f, 285f), (17f, 135f)]),
            [systems[4]] = new(Spread * new Vector2(1510f, 400f), new Color("e8fff4"), [(1.1f, 5f), (1.7f, 188f), (5.8f, 75f), (10.2f, 325f), (20f, 215f)]),
            [systems[5]] = new(Spread * new Vector2(760f, 400f), new Color("8fd4ff"), [(0.9f, 185f), (1.45f, 350f), (4.4f, 130f), (8.2f, 28f), (16f, 250f)]),
            [StarSystemCatalog.Crossing] = new(Spread * new Vector2(-330f, 0f), new Color("fff3d6"),
                [(0.9f, 180f), (1.5f, 5f), (2.8f, 255f), (5.2f, 70f), (9.4f, 160f), (17f, 330f)]),
            [StarSystemCatalog.Pirates] = new(Spread * new Vector2(-260f, 690f), new Color("ff5a45"),
                [(0.75f, 355f), (1.25f, 185f), (2.6f, 78f), (4.9f, 140f), (8.6f, 255f), (14f, 25f)]),
        };
    }
}
