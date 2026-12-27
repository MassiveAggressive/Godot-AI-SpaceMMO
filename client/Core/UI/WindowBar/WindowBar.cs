using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The strip along the left edge of the screen, from top to bottom, like EVE Online's Neocom: a menu button, an icon per
/// <see cref="HudWindow"/>, then at the bottom the action buttons (warp, logging out) and the clock. A window's icon does what its key does
/// (<see cref="HudWindow.Toggle"/>), so touch screens need no keys: it has a line on its left while the window is
/// open, and glows amber with a dot when something happened in it
/// (<see cref="HudWindow.CallAttention"/>).
/// <para>
/// Icons are dragged into another order and taken off with a right press (kept on this computer). The menu lists every window,
/// those too: also the ones the strip has no room for on a low screen, or with a large interface.
/// </para>
/// </summary>
[GlobalClass]
public partial class WindowBar : PanelContainer
{
    /// <summary>Side of every button (the quick bar's slots are the same size).</summary>
    public const float ButtonSize = 32f;
    private const float ClockHeight = 24f;

    private readonly Dictionary<HudWindow, Button> _buttons = new();
    /// <summary>Every window, in the order of the icons.</summary>
    private readonly List<HudWindow> _windows = [];
    private readonly HashSet<string> _hidden = [];
    private Control _icons = null!;
    private VBoxContainer _actions = null!;
    private Button _menuButton = null!;
    private Label _clock = null!;
    private WindowLayer _layer = null!;
    private double _untilClock;

    public override void _Ready()
    {
        var back = UiStyle.Box(UiStyle.WindowBack with { A = 0.88f }, UiStyle.Edge with { A = 0.16f });
        back.SetBorderWidthAll(0);
        back.BorderWidthRight = 1;
        AddThemeStyleboxOverride("panel", back);
        MouseFilter = MouseFilterEnum.Stop;
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);
        _menuButton = MakeButton("Menu", "Bütün pencereler");
        _menuButton.Pressed += OpenMenu;
        column.AddChild(_menuButton);
        column.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
        // Placed by hand: a container would need room for all of them, and push the clock off a low screen.
        _icons = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        _icons.Resized += PlaceIcons;
        column.AddChild(_icons);
        _actions = new VBoxContainer();
        _actions.AddThemeConstantOverride("separation", 0);
        column.AddChild(_actions);
        _clock = UiKit.Label("", 12, UiStyle.TextDim);
        _clock.HorizontalAlignment = HorizontalAlignment.Center;
        _clock.CustomMinimumSize = new Vector2(ButtonSize, ClockHeight);
        _clock.MouseFilter = MouseFilterEnum.Stop;
        column.AddChild(_clock);
    }

    /// <summary>Adds an icon for every window, in the player's order; without one, in this order.</summary>
    public void Setup(params HudWindow[] windows)
    {
        _layer = windows[0].Layer;
        _hidden.UnionWith(ClientSettings.BarHidden);
        var order = ClientSettings.BarOrder;
        // A window the kept order does not know (new in the game) comes last.
        _windows.AddRange(windows.OrderBy(window => Array.IndexOf(order, window.Name.ToString()) is >= 0 and var place ? place : order.Length));
        foreach (var window in windows)
        {
            var button = MakeButton(window.IconName, window.TitleWithShortcut);
            button.ToggleMode = true;
            button.SetPressedNoSignal(window.IsOpen);
            button.Pressed += () =>
            {
                window.Toggle();
                button.SetPressedNoSignal(window.IsOpen); // it may only have come to the front
            };
            button.GuiInput += @event => OnIconInput(window, button, @event);
            button.SetDragForwarding(Callable.From((Vector2 _) => Drag(window, button)),
                Callable.From((Vector2 _, Variant data) => DragOver(window, data)), Callable.From((Vector2 _, Variant _) => { }));
            window.OpenChanged += open => button.SetPressedNoSignal(open);
            window.ShortcutChanged += () => button.TooltipText = window.TitleWithShortcut;
            var dot = new ColorRect
            {
                Color = UiStyle.Amber, Position = new Vector2(ButtonSize - 9, 5), Size = new Vector2(4, 4), MouseFilter = MouseFilterEnum.Ignore, Visible = false,
            };
            button.AddChild(dot);
            window.AttentionChanged += () =>
            {
                dot.Visible = window.WantsAttention;
                if (!window.WantsAttention) button.SelfModulate = Colors.White;
            };
            _icons.AddChild(button);
            _buttons[window] = button;
        }
        PlaceIcons();
    }

    /// <summary>Adds a button that does <paramref name="action"/> (not a window), above the clock.</summary>
    public Button AddAction(string iconName, string tooltip, Action action)
    {
        var button = MakeButton(iconName, tooltip);
        button.Pressed += action;
        _actions.AddChild(button);
        return button;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        // A slow pulse until the player looks.
        var pulse = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 4f);
        foreach (var (window, button) in _buttons)
        {
            if (window.WantsAttention) button.SelfModulate = Colors.White.Lerp(new Color(1.6f, 1.15f, 0.45f), pulse);
        }
        if ((_untilClock -= delta) > 0) return;
        _untilClock = 1;
        var now = DateTime.Now;
        _clock.Text = now.ToString("HH:mm");
        _clock.TooltipText = now.ToString("d MMMM yyyy, dddd", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
    }

    // ---- Icons ----

    private IEnumerable<HudWindow> Shown => _windows.Where(window => !_hidden.Contains(window.Name));

    private void PlaceIcons()
    {
        var room = Mathf.FloorToInt(_icons.Size.Y / ButtonSize);
        foreach (var button in _buttons.Values) button.Visible = false;
        var place = 0;
        foreach (var window in Shown.Take(room))
        {
            var button = _buttons[window];
            button.Visible = true;
            button.Position = new Vector2(0, place++ * ButtonSize);
            button.Size = new Vector2(ButtonSize, ButtonSize);
        }
    }

    private void OnIconInput(HudWindow window, Button button, InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } press) return;
        button.AcceptEvent();
        _layer.OpenMenu(press.GlobalPosition, menu =>
        {
            menu.Item(window.IsOpen ? "Kapat" : "Aç", window.IsOpen ? window.Close : window.Open);
            menu.Item("Çubuktan kaldır", () => ShowIcon(window, false));
        });
    }

    private void ShowIcon(HudWindow window, bool shown)
    {
        if (shown) _hidden.Remove(window.Name);
        else _hidden.Add(window.Name);
        ClientSettings.BarHidden = _hidden.ToArray();
        PlaceIcons();
    }

    private Variant Drag(HudWindow window, Button button)
    {
        button.SetDragPreview(new TextureRect
        {
            Texture = button.Icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = new Vector2(18, 18), Modulate = UiStyle.Accent,
        });
        return DragPrefix + window.Name;
    }

    private const string DragPrefix = "bar:";

    /// <summary>An icon held over another one's place takes it at once; the order is kept when the drag ends.</summary>
    private bool DragOver(HudWindow over, Variant data)
    {
        if (data.VariantType != Variant.Type.String || !data.AsString().StartsWith(DragPrefix)) return false;
        if (_windows.Find(window => DragPrefix + window.Name == data.AsString()) is not { } dragged) return false;
        if (dragged == over) return true;
        // The icons are equally big: the dragged one is under the pointer now, so they do not swap back and forth.
        var to = _windows.IndexOf(over);
        _windows.Remove(dragged);
        _windows.Insert(to, dragged);
        _reordered = true;
        PlaceIcons();
        return true;
    }

    /// <summary>The order changed during the drag; kept when it ends, wherever that is.</summary>
    private bool _reordered;

    public override void _Notification(int what)
    {
        if (what != NotificationDragEnd || !_reordered) return;
        _reordered = false;
        ClientSettings.BarOrder = _windows.Select(window => window.Name.ToString()).ToArray();
    }

    // ---- Menu ----

    private void OpenMenu() => _layer.OpenMenu(_menuButton.GetGlobalRect().Position + new Vector2(ButtonSize + 1, 0), menu =>
    {
        foreach (var window in _windows) menu.Item(window.TitleWithShortcut, window.Open, icon: window.IconName);
        menu.AddSeparator();
        if (_hidden.Count > 0) menu.Item("Bütün simgeleri göster", () =>
        {
            foreach (var window in _windows.Where(window => _hidden.Contains(window.Name)).ToList()) ShowIcon(window, true);
        });
        menu.Item("Pencereleri kapat (Ctrl+Shift+W)", _layer.CloseAll);
        menu.Item("Pencereleri ilk yerlerine getir", _layer.ResetAll);
    });

    private static Button MakeButton(string iconName, string tooltip)
    {
        var button = new Button
        {
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(ButtonSize, ButtonSize),
            Icon = UiStyle.Icon(iconName),
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center,
            TooltipText = tooltip,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        button.AddThemeConstantOverride("icon_max_width", 18);
        button.AddThemeColorOverride("icon_normal_color", UiStyle.TextDim);
        button.AddThemeColorOverride("icon_hover_color", Colors.White);
        button.AddThemeColorOverride("icon_pressed_color", UiStyle.Heading);
        button.AddThemeColorOverride("icon_hover_pressed_color", Colors.White);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            button.AddThemeStyleboxOverride(state, UiStyle.BarButtonBox(state));
        return button;
    }

    /// <summary>The button of <paramref name="window"/> (e.g. to dim it).</summary>
    public Button? ButtonOf(HudWindow window) => _buttons.GetValueOrDefault(window);
}
