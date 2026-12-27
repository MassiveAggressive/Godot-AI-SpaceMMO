using System.Linq;
using System.Threading.Tasks;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.UI;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Test helper: with <c>--window-test</c> (debug builds) handles the HUD's windows with synthetic input events, the way a
/// player does, once in game: catching on edges, joining as tabs and pulling them apart, folding, locking, resizing, moving
/// together, filling the screen, the keys, another screen size. Each thing checked is a <c>[WindowTest] OK</c> or <c>FAIL</c> line, the last line
/// is <c>RESULT</c>; then the game closes. <c>--window-test=folder</c> also saves pictures there (needs a window).
/// It moves the player's windows about, so it starts and ends by putting them all back. Added by <see cref="Autopilot"/>.
/// </summary>
public partial class WindowTest : Node
{
    private WindowLayer _layer = null!;
    private Vector2 _pointer;
    private int _passed;
    private int _failed;
    /// <summary>Where the window asked for was just before it was let go.</summary>
    private Vector2 _held, _heldEnd;

    public override async void _Ready()
    {
        while (NetworkClient.Instance.CurrentState != NetworkClient.State.InGame) await Frames(10);
        await Frames(90);
        _layer = (WindowLayer)GetTree().Root.FindChild("Windows", true, false);
        try
        {
            await Run();
        }
        catch (System.Exception error)
        {
            Check("ran to the end", false, error.ToString());
        }
        _layer.ResetAll();
        await Frames(5);
        GD.Print($"[WindowTest] RESULT {_passed} OK, {_failed} FAIL");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task Run()
    {
        var (hangar, skills, quests) = (Window("HangarWindow"), Window("SkillWindow"), Window("QuestWindow"));
        var (log, map, ship, pilot, chat) = (Window("LogBookWindow"), Window("MapWindow"), Window("ShipStatsWindow"), Window("PlayerStatsWindow"), Window("ChatPanel"));
        _layer.ResetAll();
        await Frames(5);
        await Picture("start");
        var logHome = log.GetRect();

        // Catching: 6 px short of the left edge and the top.
        log.Open();
        quests.Open();
        await Frames(3);
        await DragTitle(log, new Vector2(6, 6) - log.Position);
        Check("catches the screen's corner", log.Position == Vector2.Zero, log.Position);
        await DragTitle(quests, new Vector2(log.GetRect().End.X + 7, 5) - quests.Position, picture: "catching", held: quests);
        Check("not before it is let go", _held == new Vector2(log.GetRect().End.X + 7, 5), _held);
        Check("catches the window beside it", quests.Position == new Vector2(log.GetRect().End.X, 0), quests.Position);
        await DragTitle(quests, new Vector2(7, 7), alt: true);
        Check("Alt lets it go anywhere", quests.Position == new Vector2(log.GetRect().End.X + 7, 7), quests.Position);
        await DragTitle(quests, new Vector2(-7, -7));

        // Moving together.
        await DragTitle(log, new Vector2(120, 90), shift: true);
        Check("Shift takes the touching window along", quests.Position == log.Position + new Vector2(log.Size.X, 0) && log.Position == new Vector2(120, 90), $"{log.Position} {quests.Position}");

        // Resizing.
        var before = log.GetRect();
        await DragBy(log.GlobalPosition + new Vector2(log.Size.X / 2, log.Size.Y - 2), new Vector2(0, 60));
        Check("resizes by its lower edge", log.Position == before.Position && Mathf.IsEqualApprox(log.Size.Y, before.Size.Y + 60), log.GetRect());

        var free = _layer.Size.Y - log.GetRect().End.Y;
        // Nearer to the screen's edge than to the lower edge of the chat.
        await DragBy(log.GlobalPosition + new Vector2(log.Size.X / 2, log.Size.Y - 2), new Vector2(0, free - 2), picture: "resizing", held: log);
        Check("a dragged edge follows the pointer", Mathf.IsEqualApprox(_heldEnd.Y, _layer.Size.Y - 2), _heldEnd);
        Check("and catches the screen's when let go", Mathf.IsEqualApprox(log.GetRect().End.Y, _layer.Size.Y) && log.Position == before.Position, log.GetRect());
        await DragBy(log.GlobalPosition + new Vector2(log.Size.X / 2, log.Size.Y - 2), new Vector2(0, -free));

        // Joining and pulling apart.
        var place = log.GetRect();
        await DragOnto(quests, log, picture: "joining");
        Check("dropped on a title bar it becomes a tab", quests.Stack == log.Stack && quests.Visible && !log.Visible && log.IsOpen, "");
        Check("the tab takes the place", quests.Position == place.Position, quests.GetRect());
        skills.Open();
        await Frames(3);
        await DragOnto(skills, quests);
        await Picture("tabs");
        Check("a third tab", log.Stack.OpenCount == 3, log.Stack.OpenCount);
        await Click(TabCentre(skills, log));
        Check("a press shows the tab", log.Visible && !skills.Visible && !quests.Visible, "");
        await DragBy(TabCentre(log, log), TabCentre(log, quests) + new Vector2(20, 0) - TabCentre(log, log));
        Check("a tab dragged along the bar changes places", log.Stack.Members.IndexOf(quests) == 0 && log.Stack.OpenCount == 3, string.Join(',', log.Stack.Members.Select(member => member.Name)));
        log.Close();
        await Frames(2);
        Check("closing a tab shows the next", !log.IsOpen && (quests.Visible ^ skills.Visible), "");
        log.Toggle();
        await Frames(2);
        Check("an opened tab comes back to its place", log.Visible && log.Stack.OpenCount == 3, "");
        await DragBy(TabCentre(log, log), new Vector2(40, 200));
        Check("a tab pulled off is a window", log.Stack.Members.Count == 1 && log.Visible && quests.Stack == skills.Stack && (quests.Visible ^ skills.Visible), log.GetRect());

        // Folding.
        var height = log.Size.Y;
        await DoubleClick(log.Tabs.GetGlobalRect().Position + new Vector2(30, 10));
        await Picture("folded");
        Check("a double press folds it up", log.Stack.Collapsed && log.Size.Y <= log.TitleHeight + 4, log.Size);
        log.Toggle();
        await Frames(3);
        Check("its key unfolds it", !log.Stack.Collapsed && log.Visible && Mathf.IsEqualApprox(log.Size.Y, height), log.Size);
        var chatBottom = chat.GetRect().End.Y;
        chat.ToggleCollapsed();
        await Frames(3);
        Check("at the bottom it folds down", Mathf.IsEqualApprox(chat.GetRect().End.Y, chatBottom), chat.GetRect());
        chat.Open();
        await Frames(3);
        Check("and unfolds up", Mathf.IsEqualApprox(chat.GetRect().End.Y, chatBottom), chat.GetRect());

        // Locking.
        log.Stack.Pinned = true;
        var locked = log.Position;
        await DragTitle(log, new Vector2(50, 50));
        Check("a locked window stays", log.Position == locked, log.Position);

        // Keys.
        log.BringToFront();
        await Key(Godot.Key.W, ctrl: true);
        Check("Ctrl+W closes the active window", !log.IsOpen && quests.IsOpen, "");
        log.Open();
        await Key(Godot.Key.W, ctrl: true, shift: true);
        Check("Ctrl+Shift+W leaves the locked and the always-on ones", log.IsOpen && !quests.IsOpen && !skills.IsOpen && map.IsOpen && ship.IsOpen, "");
        log.ResetPlace();
        await Frames(2);
        Check("put back where it was", log.GetRect() == logHome && !log.Stack.Pinned, log.GetRect());

        // Covered windows come to the front with their key instead of closing.
        hangar.Open();
        await Frames(3);
        log.Toggle();
        await Frames(2);
        Check("a covered window comes to the front", log.IsOpen && log.IsActive, "");
        log.Toggle();
        Check("then closes", !log.IsOpen, "");

        // Full screen, small panels as tabs.
        var restore = hangar.GetRect();
        hangar.ToggleMaximized();
        await Frames(3);
        await Picture("maximized");
        Check("fills the room beside the bar", hangar.GetRect() == new Rect2(Vector2.Zero, _layer.Size), hangar.GetRect());
        hangar.ToggleMaximized();
        await Frames(3);
        Check("and goes back", hangar.GetRect() == restore, $"{hangar.GetRect()} {restore}");
        hangar.Close();
        await DragOnto(pilot, ship);
        await Frames(3);
        Check("small panels join too", pilot.Stack == ship.Stack && pilot.Visible, pilot.GetRect());

        // The bar.
        var bar = _layer.GetParent().GetNode<WindowBar>("WindowBar");
        Vector2 Icon(HudWindow window) => bar.ButtonOf(window)!.GetGlobalRect().GetCenter();
        await Click(Icon(log));
        Check("an icon opens its window", log.IsOpen && bar.ButtonOf(log)!.ButtonPressed, "");
        await Click(Icon(log));
        Check("and closes it", !log.IsOpen && !bar.ButtonOf(log)!.ButtonPressed, "");
        var (first, last) = (Icon(hangar), Icon(chat));
        await DragBy(first, last + new Vector2(0, 12) - first);
        Check("an icon is dragged to another place", Icon(hangar) == last && !hangar.IsOpen, Icon(hangar));
        await DragBy(last, first + new Vector2(0, -12) - last);
        Check("and back", Icon(hangar) == first, Icon(hangar));

        // Another screen size.
        var root = GetTree().Root;
        var (size, mapGap) = (root.ContentScaleSize, _layer.Size - map.GetRect().End);
        var aspect = root.ContentScaleAspect;
        root.ContentScaleAspect = Godot.Window.ContentScaleAspectEnum.Ignore; // exactly these sizes, whatever the window's shape
        root.ContentScaleSize = new Vector2I(1500, 900);
        await Frames(5);
        Check("keeps its distance to the edge on another screen", (_layer.Size - map.GetRect().End).DistanceTo(mapGap) < 1.5f, $"{_layer.Size} {map.GetRect()} {mapGap}");
        root.ContentScaleSize = new Vector2I(800, 420);
        await Frames(5);
        Check("a low screen keeps the clock, the last icons are left to the menu", bar.GetGlobalRect().End.Y <= _layer.Size.Y + 0.5f
            && bar.ButtonOf(hangar)!.Visible && !bar.ButtonOf(Window("SettingsWindow"))!.Visible, bar.GetGlobalRect());
        Check("every window is on it", _layer.Windows.Where(window => window.Visible).All(window => new Rect2(Vector2.Zero, _layer.Size).Encloses(window.GetRect())), "");
        root.ContentScaleSize = size;
        root.ContentScaleAspect = aspect;
        await Frames(5);
        quests.CallAttention();
        await Frames(20);
        await Picture("attention");
        Check("wants attention until opened", quests.WantsAttention, "");
        quests.Open();
        Check("opened, it does no longer", !quests.WantsAttention, "");
        await Click(quests.Tabs.GetGlobalRect().Position + new Vector2(30, 10), MouseButton.Right);
        await Frames(5);
        await Picture("menu");
        GetViewport().GuiReleaseFocus();
    }

    private HudWindow Window(string name) => _layer.GetNode<HudWindow>(name);

    /// <summary>The middle of <paramref name="tab"/>'s tab on the bar of <paramref name="shown"/>.</summary>
    private static Vector2 TabCentre(HudWindow shown, HudWindow tab) =>
        shown.Tabs.GlobalPosition + shown.Tabs.Layout().First(entry => entry.Window == tab).Rect.GetCenter();

    /// <summary>A free spot of the title bar: right of the tabs' names.</summary>
    private static Vector2 Title(HudWindow window) => window.Tabs.GlobalPosition + new Vector2(window.Tabs.Size.X - 6, window.Tabs.Size.Y / 2);

    private Task DragTitle(HudWindow window, Vector2 by, bool alt = false, bool shift = false, string picture = "", HudWindow? held = null)
    {
        window.BringToFront();
        return DragBy(Title(window), by, alt, shift, picture, held);
    }

    private Task DragOnto(HudWindow window, HudWindow onto, string picture = "")
    {
        window.BringToFront();
        // The two may overlap: the target's title is found under the dragged window.
        var from = Title(window);
        return DragBy(from, onto.Tabs.GlobalPosition + new Vector2(24, 10) - from, picture: picture);
    }

    /// <summary>Presses, moves and lets go; <paramref name="picture"/> is taken just before that.</summary>
    private async Task DragBy(Vector2 from, Vector2 by, bool alt = false, bool shift = false, string picture = "", HudWindow? held = null)
    {
        await Move(from, false);
        await Frames(2);
        Press(MouseButton.Left, true);
        await Frames(1);
        const int steps = 8;
        for (var i = 1; i <= steps; i++) await Move(from + by * i / steps, true, alt, shift);
        if (picture.Length > 0) await Picture(picture);
        if (held is not null) (_held, _heldEnd) = (held.Position, held.GetRect().End);
        Press(MouseButton.Left, false, alt: alt);
        await Frames(3);
    }

    private async Task Click(Vector2 at, MouseButton button = MouseButton.Left)
    {
        await Move(at, false);
        Press(button, true);
        await Frames(1);
        Press(button, false);
        await Frames(2);
    }

    private async Task DoubleClick(Vector2 at)
    {
        await Click(at);
        Press(MouseButton.Left, true, twice: true);
        Press(MouseButton.Left, false);
        await Frames(3);
    }

    private async Task Move(Vector2 to, bool held, bool alt = false, bool shift = false)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = to, GlobalPosition = to, Relative = to - _pointer, ButtonMask = held ? MouseButtonMask.Left : 0, AltPressed = alt, ShiftPressed = shift,
        }, true);
        _pointer = to;
        await Frames(1);
    }

    private void Press(MouseButton button, bool down, bool twice = false, bool alt = false) => GetViewport().PushInput(new InputEventMouseButton
    {
        Position = _pointer, GlobalPosition = _pointer, ButtonIndex = button, Pressed = down, DoubleClick = twice, AltPressed = alt, ButtonMask = down ? MouseButtonMask.Left : 0,
    }, true);

    private async Task Key(Key key, bool ctrl = false, bool shift = false)
    {
        foreach (var down in new[] { true, false })
            GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = down, CtrlPressed = ctrl, ShiftPressed = shift }, true);
        await Frames(2);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Picture(string name)
    {
        if (CommandLine.Value("window-test") is not { Length: > 0 } folder) return;
        await Frames(20);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{folder}/{name}.png");
    }

    private void Check(string what, bool passed, object seen)
    {
        if (passed) _passed++;
        else _failed++;
        GD.Print($"[WindowTest] {(passed ? "OK" : "FAIL")} {what}{(passed ? "" : $": {seen}")}");
    }
}
