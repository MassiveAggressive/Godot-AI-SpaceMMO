using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The warp menu (J), nested like a right-click menu: the planets of the star system one under another; hovering one opens
/// a panel beside it with its two towers and, under a line, its moons; hovering a moon opens one more with that moon's
/// towers. A tower warps there; a planet or moon itself means its left tower. The map the
/// ship is on cannot be chosen: no towers are listed for it, only its moons.
/// <para>At a portal the planets it leads to, in the neighbouring systems, are listed above the others, over a line. A digit
/// warps to that planet of the system (<see cref="ChoosePlanet"/>). While the ship gets ready the menu opens as ever, and
/// another choice changes where it goes. A second press of J closes it.</para>
/// <para>Every panel is <see cref="WarpMenuRow.Width"/> wide, whatever is written in it. A side panel's first row is level with the row it opened from, so the pointer goes straight across. If a panel would
/// not fit below, the whole menu opens higher; if not on the right, side panels open on the left. A side panel stays while
/// the pointer heads for it across other rows (<see cref="HeadsFor"/>).</para>
/// While open it covers the screen, so a press never steers the ship; one outside the panels (or Esc) closes it.
/// </summary>
[GlobalClass]
public partial class WarpMenu : Control
{
    private const float SeparatorHeight = 9f;
    /// <summary>The panel's edge and margin around its rows.</summary>
    private const int Padding = 5;
    /// <summary>A pointer this long without moving no longer heads for the side panel.</summary>
    private const double RestMs = 220;
    private const float ScreenMargin = 4f;

    /// <summary>The open panels: the planets, a planet's side panel, a moon's.</summary>
    private readonly List<Panel> _panels = [];
    private PlayerWarp _warp = null!;
    private bool _toTheLeft;
    private Vector2 _pointer;
    /// <summary>Where the pointer came from: the latest place it was at a few pixels away.</summary>
    private Vector2 _came;
    private double _movedMs;

    /// <summary>An open panel and the row its side panel is open for.</summary>
    private sealed class Panel(PanelContainer box, VBoxContainer rows)
    {
        public PanelContainer Box => box;
        public VBoxContainer Rows => rows;
        public WarpMenuRow? Opened;
    }

    public bool IsOpen => Visible;

    public void Setup(PlayerWarp warp) => _warp = warp;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    /// <summary>Opens at a point of the screen (the pointer, or under the button).</summary>
    public void OpenAt(Vector2 at)
    {
        Close();
        if (!_warp.CanAct) return;
        Visible = true;
        MoveToFront();
        _pointer = _came = GetLocalMousePosition();

        var here = Net.NetworkClient.Instance.CurrentMap!;
        var panel = AddPanel();
        if (_warp.Portal is { } portal)
        {
            foreach (var exit in portal.Exits)
                Add(panel, WarpMenuRow.Create(MapCatalog.Get(exit).Name, $"· {StarSystemCatalog.Of(exit).Name}", () => Choose(() => _warp.Pass(exit)), hint: ""));
            AddSeparator(panel);
        }
        var number = 0;
        foreach (var planet in WarpRules.Planets(here.Id))
            Add(panel, MapRow(planet, here, $"{++number}"));

        Place(panel, at);
    }

    public void Close()
    {
        CloseFrom(0);
        Visible = false;
    }

    /// <summary>The planet with this number in the list (from 1), unless there is none or the ship is there.</summary>
    public void ChoosePlanet(int number)
    {
        if (Net.NetworkClient.Instance.CurrentMap is not { } here || WarpRules.Planets(here.Id) is var planets && number > planets.Count) return;
        var planet = planets[number - 1].Id;
        if (_warp.CanReach(planet)) Choose(() => _warp.To(planet));
    }

    /// <summary>Opens the side panels of a planet and, if given, of one of its moons (screenshot tests).</summary>
    public void Show(int planetId, int moonId = 0)
    {
        foreach (var (level, map) in new[] { (0, planetId), (1, moonId) })
            if (map != 0 && _panels.Count > level && Rows(_panels[level]).FirstOrDefault(row => row.MapId == map) is { } row) OpenSide(level, row);
    }

    private void Choose(Action action)
    {
        Close();
        action();
    }

    private WarpMenuRow MapRow(MapDefinition map, MapDefinition here, string? hint)
    {
        WarpMenuRow row = null!;
        var reachable = _warp.CanReach(map.Id);
        // The planet the ship is on still opens its moons; without any there is nothing to choose.
        var opens = reachable || WarpRules.Moons(map.Id).Count > 0;
        row = WarpMenuRow.Create(map.Name, NoteOf(map), () =>
            {
                if (reachable) Choose(() => _warp.To(map.Id));
                else Open();
            }, hint, opens ? map.Id : 0, here: map.Id == here.Id || map.Id == here.Planet, opened: Open, icon: IconOf(map));
        return opens ? row : row.Dimmed();

        void Open() => OpenSide(_panels.FindIndex(panel => row.GetParent() == panel.Rows), row);
    }

    private static string NoteOf(MapDefinition map) => map.IsMoon ? $"· {MapCatalog.MoonTitle(map)}" : "";

    /// <summary>What a map has besides its towers: a station (a base, the outpost) or the portal.</summary>
    private static string IconOf(MapDefinition map) => map.HasStation ? "Hangar" : map.Portal is not null ? "Portal" : "";

    // ---- Side panels ----

    /// <summary>Opens the panel beside a planet's or a moon's row.</summary>
    private void OpenSide(int level, WarpMenuRow row)
    {
        CloseFrom(level + 1);
        var from = _panels[level];
        from.Opened = row;
        var map = MapCatalog.Get(row.MapId);
        var panel = AddPanel();
        var towers = _warp.CanReach(map.Id);
        if (towers)
            foreach (var tower in map.Towers) Add(panel, WarpMenuRow.Create(tower.Name, "", () => Choose(() => _warp.To(tower))));
        if (WarpRules.Moons(map.Id) is { Count: > 0 } moons)
        {
            if (towers) AddSeparator(panel);
            foreach (var moon in moons) Add(panel, MapRow(moon, Net.NetworkClient.Instance.CurrentMap!, null));
        }

        var size = SizeOf(panel);
        var beside = from.Box.Position;
        if (level == 0) _toTheLeft = false;
        if (!_toTheLeft && beside.X + from.Box.Size.X + size.X > Size.X - ScreenMargin && beside.X >= size.X) _toTheLeft = true;
        var x = _toTheLeft ? beside.X - size.X + 1 : beside.X + from.Box.Size.X - 1;
        // Its first row level with the row it opens from.
        panel.Box.Position = new Vector2(x, RowTop(from, row) - Padding);
        panel.Box.Size = size;
        row.AddThemeStyleboxOverride("normal", UiStyle.MenuRowBox("hover"));
    }

    private void CloseFrom(int level)
    {
        for (var i = _panels.Count - 1; i >= level; i--)
        {
            _panels[i].Box.QueueFree();
            _panels[i].Box.Visible = false;
            _panels.RemoveAt(i);
        }
        if (level == 0 || _panels.Count < level) return;
        _panels[level - 1].Opened?.RemoveThemeStyleboxOverride("normal");
        _panels[level - 1].Opened = null;
    }

    /// <summary>
    /// Puts the menu's first panel at the pointer, moved to where it fits: high enough that no side panel, level with its
    /// row, reaches below the screen.
    /// </summary>
    private void Place(Panel panel, Vector2 at)
    {
        var size = SizeOf(panel);
        var needed = size.Y;
        foreach (var row in Rows(panel).Where(row => row.MapId != 0))
        {
            var top = RowTop(panel, row, fromBox: true) - Padding;
            var moons = WarpRules.Moons(row.MapId).Count;
            var side = PanelHeight(2 + moons, moons > 0 ? 1 : 0);
            // The last moon's own panel has two rows.
            if (moons > 0) side += WarpMenuRow.Height;
            needed = Mathf.Max(needed, top + side);
        }
        panel.Box.Position = new Vector2(
            Mathf.Clamp(at.X, ScreenMargin, Mathf.Max(ScreenMargin, Size.X - size.X - ScreenMargin)),
            Mathf.Clamp(at.Y, ScreenMargin, Mathf.Max(ScreenMargin, Size.Y - needed - ScreenMargin)));
        panel.Box.Size = size;
    }

    // ---- Pointer ----

    public override void _Input(InputEvent @event)
    {
        if (!Visible || MakeInputLocal(@event) is not InputEventMouse mouse) return;
        if (mouse.Position.DistanceTo(_pointer) < 0.5f) return;
        if (mouse.Position.DistanceTo(_came) > 6f) _came = _pointer;
        _pointer = mouse.Position;
        _movedMs = Net.NetworkClient.LocalNowMs;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) Close();
        AcceptEvent(); // the wheel neither
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (!_warp.CanAct)
        {
            Close(); // destroyed, or changing maps
            return;
        }
        for (var level = _panels.Count - 1; level >= 0; level--)
        {
            var panel = _panels[level];
            if (!panel.Box.GetRect().HasPoint(_pointer)) continue;
            var row = Rows(panel).FirstOrDefault(row => row.GetGlobalRect().HasPoint(GetGlobalTransform() * _pointer));
            if (row is null || row == panel.Opened) return;
            if (panel.Opened is not null && level + 1 < _panels.Count && HeadsFor(_panels[level + 1].Box.GetRect())) return;
            if (row.MapId != 0) OpenSide(level, row);
            else CloseFrom(level + 1);
            return;
        }
    }

    /// <summary>
    /// The pointer is on its way to the side panel: within the wedge from where it came to that panel's near edge, and it
    /// moved just now.
    /// </summary>
    private bool HeadsFor(Rect2 side)
    {
        if (Net.NetworkClient.LocalNowMs - _movedMs > RestMs) return false;
        var edge = _toTheLeft ? side.End.X : side.Position.X;
        if (Mathf.Abs(edge - _pointer.X) >= Mathf.Abs(edge - _came.X)) return false;
        return Geometry2D.PointIsInsideTriangle(_pointer, _came, new Vector2(edge, side.Position.Y - 8), new Vector2(edge, side.End.Y + 8));
    }

    // ---- Building ----

    private Panel AddPanel()
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        box.AddThemeStyleboxOverride("panel", UiStyle.MenuBox(Padding));
        var rows = UiKit.Column(0);
        box.AddChild(rows);
        AddChild(box);
        var panel = new Panel(box, rows);
        _panels.Add(panel);
        return panel;
    }

    private static void Add(Panel panel, WarpMenuRow row) => panel.Rows.AddChild(row);

    private static void AddSeparator(Panel panel) =>
        panel.Rows.AddChild(new HSeparator { CustomMinimumSize = new Vector2(0, SeparatorHeight), MouseFilter = MouseFilterEnum.Ignore });

    private static IEnumerable<WarpMenuRow> Rows(Panel panel) => panel.Rows.GetChildren().OfType<WarpMenuRow>();

    private static float PanelHeight(int rows, int separators) => rows * WarpMenuRow.Height + separators * SeparatorHeight + 2 * Padding;

    private static Vector2 SizeOf(Panel panel) => panel.Box.GetCombinedMinimumSize();

    /// <summary>The top of a row: on the screen, or below its panel's top. Counted, as the container lays out only later.</summary>
    private static float RowTop(Panel panel, WarpMenuRow row, bool fromBox = false)
    {
        var top = fromBox ? Padding : panel.Box.Position.Y + Padding;
        foreach (var child in panel.Rows.GetChildren())
        {
            if (child == row) break;
            top += child is HSeparator ? SeparatorHeight : WarpMenuRow.Height;
        }
        return top;
    }
}
