using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The row of icon buttons flush in the top left corner: one per <see cref="HudWindow"/>, side by side without gaps,
/// and action buttons after them (logging out). A window's button opens or closes it and stays lit while it is open;
/// its tooltip names the window and its shortcut. The buttons do what the keyboard shortcuts do, so touch screens
/// need no keys.
/// </summary>
[GlobalClass]
public partial class WindowBar : PanelContainer
{
    /// <summary>Side of every button (the quick bar's slots are the same size).</summary>
    public const float ButtonSize = 32f;

    private readonly Dictionary<HudWindow, Button> _buttons = new();
    private HBoxContainer _row = null!;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiStyle.Box(UiStyle.WindowBack with { A = 0.8f }));
        _row = new HBoxContainer();
        _row.AddThemeConstantOverride("separation", 0);
        AddChild(_row);
    }

    /// <summary>Adds a button for every window, in this order.</summary>
    public void Setup(params HudWindow[] windows)
    {
        foreach (var window in windows)
        {
            var button = MakeButton(window.IconName, window.TitleWithShortcut);
            button.ToggleMode = true;
            button.SetPressedNoSignal(window.IsOpen);
            button.Pressed += window.Toggle;
            window.OpenChanged += open => button.SetPressedNoSignal(open);
            window.ShortcutChanged += () => button.TooltipText = window.TitleWithShortcut;
            _row.AddChild(button);
            _buttons[window] = button;
        }
    }

    /// <summary>Adds a button that does <paramref name="action"/> (not a window), after the window buttons.</summary>
    public Button AddAction(string iconName, string tooltip, System.Action action)
    {
        var button = MakeButton(iconName, tooltip);
        button.Pressed += action;
        _row.AddChild(button);
        return button;
    }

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
        button.AddThemeColorOverride("icon_hover_pressed_color", UiStyle.Heading);
        // Bare icons side by side; an open window's has a line under it.
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            button.AddThemeStyleboxOverride(state, UiStyle.IconButtonBox(state));
        return button;
    }

    /// <summary>The button of <paramref name="window"/> (e.g. to dim it).</summary>
    public Button? ButtonOf(HudWindow window) => _buttons.GetValueOrDefault(window);
}
