using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The left part of a window's title bar: its icon and name, or, when it shares its place with others
/// (<see cref="WindowStack"/>), a tab for each open one. Dragging it moves the window; a tab dragged along the bar
/// changes its place, dragged off it becomes a window of its own (<see cref="WindowLayer"/> does the dragging). A
/// double press folds the window up, a right press opens its menu, a middle press closes the tab.
/// </summary>
public partial class WindowTabs : Control
{
    private const float Pad = 8f;
    private const float Gap = 5f;

    private readonly HudWindow _window;
    private HudWindow? _hovered;

    public WindowTabs(HudWindow window)
    {
        _window = window;
        MouseFilter = MouseFilterEnum.Stop;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ClipContents = true;
        MouseExited += () => Hover(null);
    }

    private float IconSize => _window.Compact ? 13f : 15f;
    private int FontSize => _window.Compact ? 12 : 14;
    private float IconTab => IconSize + 2 * Pad;

    private List<HudWindow> Windows => _window.Stack.OpenCount > 1 ? _window.Stack.Open.ToList() : [_window];

    /// <summary>Room for the icons at least; the names are cut short.</summary>
    public override Vector2 _GetMinimumSize() => new(Windows.Count * IconTab, 0);

    public void Refresh()
    {
        UpdateMinimumSize();
        QueueRedraw();
    }

    /// <summary>Every tab and where it is; the names get their full width as long as all of them fit.</summary>
    public List<(HudWindow Window, Rect2 Rect)> Layout()
    {
        var windows = Windows;
        if (windows.Count == 1) return [(windows[0], new Rect2(0, 0, Size.X, Size.Y))];
        var widths = windows.Select(window => IconTab + Gap + UiStyle.Font.GetStringSize(NameOf(window), fontSize: FontSize).X).ToList();
        var names = widths.Sum() - windows.Count * IconTab;
        var share = names <= 0 ? 1f : Mathf.Clamp((Size.X - windows.Count * IconTab) / names, 0f, 1f);
        var tabs = new List<(HudWindow, Rect2)>();
        var x = 0f;
        for (var i = 0; i < windows.Count; i++)
        {
            var width = Mathf.Floor(IconTab + (widths[i] - IconTab) * share);
            tabs.Add((windows[i], new Rect2(x, 0, width, Size.Y)));
            x += width;
        }
        return tabs;
    }

    /// <summary>What a tab says: the name without what the title adds to it ("Gemi · Mızrak").</summary>
    private static string NameOf(HudWindow window) => window.Title.Split(" · ")[0];

    private HudWindow? TabAt(Vector2 at)
    {
        foreach (var (window, rect) in Layout())
            if (rect.HasPoint(at)) return window;
        return null;
    }

    public override void _Draw()
    {
        var tabs = Layout();
        var active = _window.IsActive;
        foreach (var (window, rect) in tabs)
        {
            var shown = window == _window;
            var alone = tabs.Count == 1;
            if (!alone)
            {
                if (shown) DrawRect(rect, UiStyle.Lift with { A = 0.07f });
                else if (window == _hovered) DrawRect(rect, UiStyle.Lift with { A = 0.04f });
                if (shown) DrawRect(new Rect2(rect.Position.X, rect.End.Y - 1, rect.Size.X, 1), UiStyle.Accent with { A = active ? 1f : 0.5f });
            }
            var color = shown && active ? UiStyle.Heading : window == _hovered && !alone ? UiStyle.Text : UiStyle.TextDim;
            if (window.WantsAttention) color = UiStyle.Amber;
            if (UiStyle.Icon(window.IconName) is { } icon)
                DrawTextureRect(icon, new Rect2(rect.Position.X + Pad, Mathf.Round((rect.Size.Y - IconSize) / 2), IconSize, IconSize), false, color);
            var x = rect.Position.X + Pad + IconSize + Gap;
            var room = rect.End.X - x - 2;
            if (room < 10) continue;
            var font = UiStyle.Font;
            var y = Mathf.Round((rect.Size.Y - font.GetHeight(FontSize)) / 2 + font.GetAscent(FontSize));
            DrawString(font, new Vector2(x, y), alone ? window.Title : NameOf(window), HorizontalAlignment.Left, room, FontSize, color);
        }
    }

    public override string _GetTooltip(Vector2 atPosition) =>
        _window.Stack.OpenCount > 1 && TabAt(atPosition) is { } window ? window.TitleWithShortcut : "";

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                Hover(TabAt(motion.Position));
                return; // the layer drags
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                var tab = TabAt(press.Position);
                if (press.DoubleClick) _window.ToggleCollapsed();
                else if (_window.Stack.OpenCount > 1 && tab is not null) _window.Layer.PressTab(tab, press.GlobalPosition);
                else _window.Layer.PressTitle(_window, press.GlobalPosition);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } press:
                var asked = TabAt(press.Position) ?? _window;
                if (asked != _window) asked.Open();
                asked.OpenMenu(press.GlobalPosition);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: true } press when _window.Stack.OpenCount > 1:
                TabAt(press.Position)?.Close();
                break;
            default:
                return; // the wheel is the window's
        }
        AcceptEvent();
    }

    private void Hover(HudWindow? window)
    {
        if (_hovered == window) return;
        _hovered = window;
        QueueRedraw();
    }
}
