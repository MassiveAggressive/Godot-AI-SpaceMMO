using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star chart (in the <see cref="StarSystemWindow"/>), drawn after EVE Online's: two pictures of the systems of
/// <see cref="StarSystemCatalog"/> that melt into each other as it zooms (<see cref="_detail"/>).
/// <para>From afar only the stars show, as dots of a fixed size with their names, joined by the links between systems;
/// the current system's star is ringed in green.</para>
/// <para>Up close only one system shows (<see cref="_focus"/>), nothing of the others nor of the way to them. It is seen
/// from above at a slant (<see cref="Project"/>) and to scale: the orbits have real sizes in AU (<see cref="Layout"/>, a
/// bar in the corner gives the measure) and the planets are tiny next to them. So from the whole system a planet is a glowing point, bright as a big star, and its
/// moons cannot be told from it; zooming in on it, it grows into a lit globe and the moons come out around it. Faint
/// lines join linked planets, brighter for the one under the pointer; the pirates' one-way links are arrows. Bases carry
/// the hangar mark, the current map is ringed in green and hovering a map tells what it is.</para>
/// <para>It opens on the system the player is in. The wheel zooms around the pointer, dragging (any button) moves the
/// chart, pressing a star or a planet flies to it, and the buttons in the corner do the same for touch.</para>
/// <para>While <see cref="Picking"/> (the test jump of debug builds), a press on a map other than the current one (released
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
        public float UnitsPerAu => SystemRadius / Planets[^1].Au;
    }

    /// <summary>The outermost orbit of every system, in layout units; the planets and moons are in proportion to it.</summary>
    private const float SystemRadius = 290f;
    /// <summary>The slant the systems are seen at: the height of a circle to its width, and how far its long side is turned.</summary>
    private const float Slant = 0.46f, Roll = -0.13f;
    /// <summary>Room for a whole system with its names.</summary>
    private static readonly Vector2 SystemFrame = new(SystemRadius * 2f + 90f, SystemRadius * 2f * Slant + 110f);
    /// <summary>A star's true radius, and the least it is drawn with in its system, in pixels.</summary>
    private const float StarRadius = 2.2f, StarPixels = 9.5f;
    /// <summary>A star's radius on the chart of stars, in pixels at any zoom.</summary>
    private const float StarDot = 5f;
    /// <summary>The core of the point a planet or a moon is from afar, in pixels.</summary>
    private const float PlanetPoint = 4.8f, MoonPoint = 2.6f;
    /// <summary>The system is gone when the view is this many times closer than the whole galaxy, and whole when it is
    /// at this share of the view that shows all of it.</summary>
    private const float StarsOnlyZoom = 1.15f, WholeSystemZoom = 0.88f;
    /// <summary>From this detail on the pointer finds maps, below it systems.</summary>
    private const float MapDetail = 0.5f;
    /// <summary>The distance in pixels between a planet and its first moon at which the moons begin to show, and at which
    /// they are in full view.</summary>
    private const float MoonsFrom = 16f, MoonsWhole = 34f;
    private const float MaxScale = 84f;
    private const float ZoomStep = 1.25f;
    /// <summary>How long the view takes to a new zoom and to another place.</summary>
    private const float ZoomSeconds = 0.22f, FlySeconds = 0.7f;
    private static readonly System.Globalization.CultureInfo Turkish = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Color PirateColor = new(0.94f, 0.34f, 0.29f);
    private static readonly Color SharedColor = new(0.72f, 0.74f, 0.8f);
    private static readonly Color HereColor = new(0.4f, 1f, 0.55f);
    private static readonly Color SelectedColor = new(1f, 0.75f, 0.25f);
    private static readonly Color OrbitColor = new(0.72f, 0.78f, 0.88f);
    private static readonly Color Background = new(0.008f, 0.012f, 0.024f, 0.96f);

    private static readonly Dictionary<StarSystemDefinition, Chart> Charts = Layout();

    /// <summary>Where each map sits, in layout units (x right, y down).</summary>
    private static readonly Dictionary<int, Vector2> Places = Place();

    private static readonly Rect2 Galaxy = Charts.Values.Select(chart => new Rect2(chart.Star, Vector2.Zero))
        .Aggregate((a, b) => a.Merge(b)).Grow(230f);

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
    /// <summary>The system shown up close.</summary>
    private StarSystemDefinition _focus = StarSystemCatalog.All[0];
    /// <summary>The last system whose globes were asked for (<see cref="StarGlobe.Surface"/>).</summary>
    private StarSystemDefinition? _painted;
    /// <summary>Pixels per layout unit.</summary>
    private float _scale = 1f;
    /// <summary>The layout point at the middle of the control.</summary>
    private Vector2 _center = Galaxy.GetCenter();
    /// <summary>1 with the system in focus in full view and nothing else, 0 with only the stars and the links between
    /// them; in between they fade.</summary>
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
    private void ShowHere(float seconds = FlySeconds)
    {
        if (NetworkClient.Instance.CurrentMap is { } map) FlyTo(StarSystemCatalog.Of(map.Id), seconds);
        else Fit(Galaxy, seconds);
    }

    /// <summary>Shows a whole system. One system's picture never turns into another's: from up close in a different
    /// system the way starts among the stars, above the new one.</summary>
    private void FlyTo(StarSystemDefinition system, float seconds = FlySeconds)
    {
        if (system != _focus && _detail > 0f && seconds > 0f)
            SetView(Charts[system].Star, Mathf.Min(_scale, FitScale(Galaxy) * StarsOnlyZoom));
        _focus = system;
        Fit(FrameOf(system), seconds);
    }

    /// <summary>Shows a planet with its moons (a moon's planet for a moon).</summary>
    private void FlyTo(int mapId)
    {
        var planet = PlanetOf(mapId);
        var reach = MoonsOf(planet) is var moons and > 0 ? MoonOrbit(planet, moons) + 1.25f : RadiusOf(MapCatalog.Get(planet)) * 4f;
        Fit(new Rect2(Places[planet], Vector2.Zero).Grow(reach));
    }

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
        var whole = Mathf.Max(none * 1.05f, WholeSystemScale);
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp(Mathf.Log(scale / none) / Mathf.Log(whole / none), 0f, 1f));
    }

    private float FitScale(Rect2 area) => Mathf.Clamp(Mathf.Min(Size.X / area.Size.X, Size.Y / area.Size.Y), 0.01f, MaxScale);

    /// <summary>The zoom from which nothing but the system in focus shows.</summary>
    private float WholeSystemScale => FitScale(new Rect2(Vector2.Zero, SystemFrame)) * WholeSystemZoom;

    private static Rect2 FrameOf(StarSystemDefinition system) => new(Charts[system].Star - SystemFrame / 2f, SystemFrame);

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        Move((float)delta);
        if (StarGlobe.Collect()) QueueRedraw();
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

    /// <summary>A press flies to the system or the planet under it (the star: back to the whole system); while picking, it
    /// selects the map as well.</summary>
    private void Press(Vector2 at)
    {
        if (SystemAt(at) is { } system) FlyTo(system);
        else if (MapAt(at) is var map and not 0)
        {
            if (_picking && map != _shownMap) Select(map);
            if (!MapCatalog.Get(map).IsMoon) FlyTo(map);
        }
    }

    private void MoveBy(Vector2 pixels)
    {
        _fitted = null;
        MoveTo(ClampCenter(_center - pixels / _scale, _detail), _scale, 0f);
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

    /// <summary>Dragging shows the hand that grabs; the pointing hand is over anything that can be pressed.</summary>
    private void UpdateCursor() =>
        MouseDefaultCursorShape = _dragging ? CursorShape.Drag
            : _hoveredSystem is not null || _hovered != 0 ? CursorShape.PointingHand
            : CursorShape.Arrow;

    /// <summary>Zooms by <paramref name="factor"/>, keeping the layout point under <paramref name="at"/> in place. Turning
    /// the wheel on while the view still moves adds up. Between the two pictures the view is drawn to the middle of the
    /// one it goes to: from the stars into the system nearest the pointer, from the system, once it is faint, out to the galaxy.</summary>
    private void ZoomAt(Vector2 at, float factor)
    {
        _fitted = null;
        if (factor > 1f && _detail < 0.15f) _focus = NearestSystem(ToLayout(at));
        var smallest = FitScale(Galaxy) * 0.8f;
        var scale = Mathf.Clamp((_moved < 1f ? _to.Scale : _scale) * factor, smallest, MaxScale);
        var center = ToLayout(at) - (at - Size / 2f) / scale;
        var detail = DetailAt(scale);
        if (scale <= WholeSystemScale * ZoomStep && (factor > 1f || detail > 0f || _detail > 0f))
            center = (factor > 1f ? center : Galaxy.GetCenter()).Lerp(Charts[_focus].Star, factor > 1f ? detail : Mathf.Min(1f, detail * 1.8f));
        MoveTo(ClampCenter(center, detail), scale, ZoomSeconds);
    }

    /// <summary>Keeps the middle of the view within the galaxy, up close within the system in focus.</summary>
    private Vector2 ClampCenter(Vector2 center, float detail)
    {
        var system = FrameOf(_focus);
        return center.Clamp(Galaxy.Position.Lerp(system.Position, detail), Galaxy.End.Lerp(system.End, detail));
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
            if (_shownMap != 0 && system == StarSystemCatalog.Of(_shownMap))
                DrawArc(star, StarDot + 5f, 0f, Mathf.Tau, 48, HereColor with { A = shown }, 2f, true);
            var width = font.GetStringSize(system.Name, HorizontalAlignment.Left, -1, 15).X;
            DrawText(font, system.Name, star + StarNameSides[system] * new Vector2(StarDot + 12f + width / 2f, StarDot + 18f),
                15, ColorOf(system) with { A = shown });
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
            foreach (var map in MapCatalog.All.Where(map => StarSystemCatalog.Of(map.Id) == _focus))
                StarGlobe.Surface(map.Id, LookOf(map).Kind, LookOf(map).Color);
        }
        for (var i = 0; i < _focus.Planets.Count; i++)
            DrawOrbit(chart.Star, chart.Planets[i].Au * chart.UnitsPerAu, chart.Planets[i].Angle, OrbitColor, _detail);
        DrawLinks();
        DrawStar(star, StarSize, chart.Light, Mathf.Lerp(1f, 1.7f, _detail));
        foreach (var id in _focus.Planets)
        {
            var planet = MapCatalog.Get(id);
            var moonsShown = MoonsShown(id);
            var moons = moonsShown > 0f ? MapCatalog.All.Where(map => map.Planet == id).ToList() : [];
            foreach (var moon in moons)
                DrawOrbit(Places[id], MoonOrbit(id, moon.Id % 10), MoonAngle(moon.Id), OrbitColor, moonsShown * 0.8f);
            DrawBody(planet, _detail);
            foreach (var moon in moons) DrawBody(moon, moonsShown);
            DrawName(font, planet, _detail);
            foreach (var moon in moons) DrawName(font, moon, moonsShown);
        }
        // The system's name, always in the corner.
        var named = Mathf.Clamp(_detail * 2f - 1f, 0f, 1f);
        var title = _focus.Name;
        var ruler = _focus.Owner is { } owner ? Factions.Name(owner) : _focus == StarSystemCatalog.Pirates ? "Korsan bölgesi" : "Ortak bölge";
        DrawString(font, new Vector2(12f, 28f), title, HorizontalAlignment.Left, -1, 20, ColorOf(_focus) with { A = named });
        DrawString(font, new Vector2(12f, 46f), ruler, HorizontalAlignment.Left, -1, 12, UiStyle.TextDim with { A = named });
        // Not near a planet: the bodies and the moons' orbits are drawn larger than they are, and it would measure them.
        DrawMeasure(font, chart.UnitsPerAu * _scale, named * Mathf.Clamp(2f - _scale / (WholeSystemScale * 8f), 0f, 1f));
    }

    /// <summary>A bar in the bottom left corner as long as the round number of AU written on it.</summary>
    private void DrawMeasure(Font font, float pixelsPerAu, float shown)
    {
        if (shown <= 0f) return;
        // The largest of 1, 2, 5, 10, 20... (or 0.5, 0.2, 0.1...) that fits.
        var most = 130f / pixelsPerAu;
        var power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log(most) / Mathf.Log(10f)));
        var au = (most / power) switch { >= 5f => 5f, >= 2f => 2f, _ => 1f } * power;
        var (from, to) = (new Vector2(12f, Size.Y - 14f), new Vector2(12f + au * pixelsPerAu, Size.Y - 14f));
        var color = OrbitColor with { A = 0.7f * shown };
        DrawLine(from, to, color, 1f);
        foreach (var end in new[] { from, to }) DrawLine(end - new Vector2(0f, 4f), end + new Vector2(0f, 4f), color, 1f);
        DrawString(font, from - new Vector2(0f, 8f), AuText(au), HorizontalAlignment.Left, -1, 12, color);
    }

    private static string AuText(float au) => au.ToString("0.###", Turkish) + " AU";

    /// <summary>The star in focus in pixels: a dot from afar, never small in its system, its true size from near.</summary>
    private float StarSize => Mathf.Lerp(StarDot, Mathf.Max(StarPixels, StarRadius * _scale), _detail);

    /// <summary>A burning disc in its glow; <paramref name="strength"/> above 1 spreads the glow.</summary>
    private void DrawStar(Vector2 at, float radius, Color light, float strength)
    {
        var alpha = Mathf.Min(strength, 1f);
        var spread = Mathf.Max(strength, 1f);
        // Up close the glow does not grow with the star, or it would fill the view.
        var glow = Mathf.Min(radius * 4f, radius + 60f) * spread;
        DrawGlow(at, new Vector2(glow, glow) * 1.5f, light with { A = 0.35f * alpha });
        DrawGlow(at, new Vector2(glow, glow), light with { A = 0.8f * alpha });
        if (spread > 1f) DrawGlow(at, new Vector2(glow * 2.6f, 3f), light.Lightened(0.4f) with { A = 0.5f * (spread - 1f) });
        DrawCircle(at, radius, light.Lightened(0.35f) with { A = alpha }, antialiased: true);
        DrawGlow(at, new Vector2(radius, radius) * 1.25f, Colors.White with { A = alpha });
    }

    private void DrawGlow(Vector2 at, Vector2 reach, Color color) =>
        DrawTextureRect(StarGlobe.Glow, new Rect2(at - reach, reach * 2f), false, color);

    /// <summary>An orbit, brightest at its planet and fading along the way the planet has come.</summary>
    private void DrawOrbit(Vector2 around, float orbit, float angle, Color color, float shown)
    {
        const int Steps = 160;
        var points = new Vector2[Steps + 1];
        var colors = new Color[Steps + 1];
        for (var i = 0; i <= Steps; i++)
        {
            var back = Mathf.SmoothStep(0f, 1f, i / (float)Steps); // closer together at the planet, where it is seen from near
            points[i] = ToScreen(around + Project(orbit, angle - back * 360f));
            colors[i] = color with { A = Mathf.Lerp(0.5f, 0.14f, Mathf.Sqrt(back)) * shown };
        }
        DrawPolylineColors(points, colors, 1.2f, true);
    }

    /// <summary>The links between the planets in focus: faint, but bright for the planet under the pointer.
    /// They are for the whole system: near a planet they are gone.</summary>
    private void DrawLinks()
    {
        var shown = _detail * Mathf.Clamp(2f - _scale / (WholeSystemScale * 4f), 0f, 1f);
        if (shown <= 0f) return;
        var star = Charts[_focus].Star;
        var hovered = _hovered != 0 ? PlanetOf(_hovered) : 0;
        foreach (var map in _focus.Planets.Select(MapCatalog.Get))
        foreach (var gate in map.Gates)
        {
            if (gate.ExitOnly || StarSystemCatalog.LeavesSystem(map.Id, gate)) continue; // drawn from the side that jumps
            var target = MapCatalog.Get(gate.TargetMapId);
            var oneWay = target.FindGate(gate.TargetGateId) is { ExitOnly: true };
            if (target.IsMoon || !oneWay && map.Id > target.Id) continue; // once a pair
            var bright = hovered == map.Id || hovered == target.Id;
            var color = ColorOf(_focus) with { A = (bright ? 0.9f : oneWay ? 0.3f : 0.2f) * shown };
            var (a, b) = (Places[map.Id], Places[target.Id]);
            // A link that would run into the star bends around it.
            var near = Geometry2D.GetClosestPointToSegment(star, a, b) - star;
            var bend = (a + b) / 2f;
            if (near.Length() is > 0.01f and < 9f) bend += near.Normalized() * (9f - near.Length()) * 2.5f;
            var (from, middle, to) = (ToScreen(a), ToScreen(bend), ToScreen(b));
            var (gapA, gapB) = (BodySize(map) + 7f, BodySize(target) + 7f);
            if (from.DistanceTo(to) < gapA + gapB + 4f) continue;
            from += (middle - from).Normalized() * gapA;
            to += (middle - to).Normalized() * gapB;
            DrawPolyline(Enumerable.Range(0, 17).Select(i => i / 16f)
                .Select(t => from.Lerp(middle, t).Lerp(middle.Lerp(to, t), t)).ToArray(), color, bright ? 1.8f : 1f, true);
            if (!oneWay) continue;
            var direction = (to - middle).Normalized();
            var side = direction.Orthogonal() * 4f;
            DrawColoredPolygon([to, to - direction * 9f + side, to - direction * 9f - side], color with { A = Mathf.Min(1f, color.A * 2f) });
        }
    }

    /// <summary>A planet or a moon in pixels: its true size, but never less than the point it is from afar.</summary>
    private float BodySize(MapDefinition map) => Mathf.Max(RadiusOf(map) * _scale, map.IsMoon ? MoonPoint : PlanetPoint);

    /// <summary>A planet or a moon: a glowing point from afar that turns into a globe lit by the star as it grows; with
    /// its marks (current, selected, under the pointer).</summary>
    private void DrawBody(MapDefinition map, float shown)
    {
        var at = ToScreen(Places[map.Id]);
        var size = RadiusOf(map) * _scale;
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
                DrawGlow(at, new Vector2(reach * 1.35f, 1.6f), light with { A = 0.7f * left });
                DrawGlow(at, new Vector2(1.6f, reach * 1.35f), light with { A = 0.7f * left });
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
        marked != 0 && (map.Id == marked || !map.IsMoon && PlanetOf(marked) == map.Id && MoonsShown(map.Id) < 0.5f);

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
        var outward = Places[map.Id] - Charts[_focus].Star;
        var side = !map.IsMoon && Mathf.Abs(outward.Y) * _scale < 34f && Mathf.Abs(outward.X) * _scale < 150f
            ? new Vector2(Mathf.Sign(outward.X), 0f)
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

    /// <summary>A body's true radius: small next to its orbit, the gas giants larger.</summary>
    private static float RadiusOf(MapDefinition map) => map.IsMoon ? 0.14f + 0.035f * (map.Id % 3) : LookOf(map).Kind switch
    {
        StarSurface.Gas => map.Owner is not null && MapCatalog.NumberOf(map.Id) is 5 or 7 ? 0.68f : 0.88f,
        StarSurface.Earth or StarSurface.City => 0.48f,
        _ => map.Owner is null && !map.Pirate ? 0.5f : 0.4f,
    };

    /// <summary>The planet a map is or circles.</summary>
    private static int PlanetOf(int mapId) => MapCatalog.Get(mapId).Planet ?? mapId;

    private static int MoonsOf(int planetId) => MapCatalog.All.Count(map => map.Planet == planetId);

    /// <summary>How far a planet's <paramref name="number"/>th moon circles from it.</summary>
    private static float MoonOrbit(int planetId, int number) => RadiusOf(MapCatalog.Get(planetId)) + 0.45f + 0.85f * number;

    /// <summary>Where a moon is on its orbit, in degrees: a planet's moons lie well apart.</summary>
    private static float MoonAngle(int moonId) => moonId / 10 * 67f + moonId % 10 * 137.5f;

    /// <summary>How much of a planet's moons shows: nothing while they cannot be told from it.</summary>
    private float MoonsShown(int planetId) =>
        Mathf.Clamp((MoonOrbit(planetId, 1) * _scale - MoonsFrom) / (MoonsWhole - MoonsFrom), 0f, 1f) * _detail;

    /// <summary>The system around <paramref name="point"/> while the chart shows stars; up close, the one in focus if the
    /// point is on its star.</summary>
    private StarSystemDefinition? SystemAt(Vector2 point)
    {
        if (_detail >= MapDetail)
            return ToScreen(Charts[_focus].Star).DistanceTo(point) <= StarSize + 2f && MapAt(point) == 0 ? _focus : null;
        var nearest = NearestSystem(ToLayout(point));
        return Charts[nearest].Star.DistanceTo(ToLayout(point)) <= 210f ? nearest : null;
    }

    private static StarSystemDefinition NearestSystem(Vector2 place) => Charts.MinBy(pair => pair.Value.Star.DistanceTo(place)).Key;

    /// <summary>The map in focus under <paramref name="point"/>, or 0; none while the stars show.</summary>
    private int MapAt(Vector2 point)
    {
        if (_detail < MapDetail) return 0;
        var (nearest, best) = (0, 10f);
        foreach (var map in MapCatalog.All)
        {
            if (StarSystemCatalog.Of(map.Id) != _focus || map.IsMoon && MoonsShown(map.Planet!.Value) < 0.5f) continue;
            var distance = ToScreen(Places[map.Id]).DistanceTo(point) - BodySize(map);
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
        return map.Id switch
        {
            MapCatalog.Crossing => (StarSurface.Rock, new Color("a08c67"), null),
            MapCatalog.MiningMap => (StarSurface.Rock, new Color("917a5f"), new Color("a8937c")),
            MapCatalog.RichMiningMap => (StarSurface.Gas, new Color("b8963f"), new Color("d8b45a")),
            MapCatalog.OuterCrossing => (StarSurface.Ice, new Color("5c6590"), null),
            MapCatalog.UberMap => (StarSurface.Gas, new Color("c04bb0"), null),
            MapCatalog.DeepMap => (StarSurface.Rock, new Color("4a4b5c"), null),
            MapCatalog.PirateFields => (StarSurface.Ice, new Color("9a6fd0"), null),
            MapCatalog.PirateOutpost => (StarSurface.City, new Color("8a94a6"), null),
            _ => (StarSurface.Rock, new Color("a84a35"), null),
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
        if (!map.IsMoon) lines.Add($"Yıldızına uzaklığı {AuText(Charts[system].Planets[system.OrbitOf(map.Id) - 1].Au)}");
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

    /// <summary>A place on an orbit as seen from the chart's slanted view, from the middle of the orbit.</summary>
    private static Vector2 Project(float orbit, float degrees)
    {
        var flat = Vector2.Right.Rotated(Mathf.DegToRad(degrees)) * orbit;
        return new Vector2(flat.X, flat.Y * Slant).Rotated(Roll);
    }

    private static Dictionary<int, Vector2> Place()
    {
        var places = new Dictionary<int, Vector2>();
        foreach (var (system, chart) in Charts)
            for (var i = 0; i < system.Planets.Count; i++)
                places[system.Planets[i]] = chart.Star + Project(chart.Planets[i].Au * chart.UnitsPerAu, chart.Planets[i].Angle);
        foreach (var moon in MapCatalog.All.Where(map => map.IsMoon))
            places[moon.Id] = places[moon.Planet!.Value] + Project(MoonOrbit(moon.Planet.Value, moon.Id % 10), MoonAngle(moon.Id));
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
            [systems[0]] = new(new Vector2(-660f, -640f), new Color("ffd98a"), [(1f, 190f), (1.52f, 345f), (5.2f, 118f), (9.58f, 232f), (19.2f, 38f)]),
            [systems[1]] = new(new Vector2(100f, -640f), new Color("ff9d5c"), [(0.8f, 10f), (1.3f, 170f), (4.6f, 295f), (8.4f, 62f), (15f, 205f)]),
            [systems[2]] = new(new Vector2(1510f, -400f), new Color("d9c2ff"), [(0.95f, 175f), (1.6f, 20f), (5.4f, 240f), (10.5f, 100f), (18.5f, 318f)]),
            [systems[3]] = new(new Vector2(760f, -400f), new Color("b58cff"), [(0.9f, 350f), (1.4f, 195f), (4.9f, 48f), (9.2f, 285f), (17f, 135f)]),
            [systems[4]] = new(new Vector2(1510f, 400f), new Color("e8fff4"), [(1.1f, 5f), (1.7f, 188f), (5.8f, 75f), (10.2f, 325f), (20f, 215f)]),
            [systems[5]] = new(new Vector2(760f, 400f), new Color("8fd4ff"), [(0.9f, 185f), (1.45f, 350f), (4.4f, 130f), (8.2f, 28f), (16f, 250f)]),
            [StarSystemCatalog.Crossing] = new(new Vector2(-330f, 0f), new Color("fff3d6"),
                [(0.9f, 180f), (1.5f, 5f), (2.8f, 255f), (5.2f, 70f), (9.4f, 160f), (17f, 330f)]),
            [StarSystemCatalog.Pirates] = new(new Vector2(-260f, 690f), new Color("ff5a45"),
                [(0.75f, 355f), (1.25f, 185f), (2.6f, 78f), (4.9f, 140f), (8.6f, 255f), (14f, 25f)]),
        };
    }
}
