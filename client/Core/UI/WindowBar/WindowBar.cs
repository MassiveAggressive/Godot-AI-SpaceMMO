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
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = UiStyle.WindowBack with { A = 0.85f },
            BorderColor = UiStyle.Edge with { A = 0.6f },
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusBottomRight = 4,
        });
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
        button.AddThemeConstantOverride("icon_max_width", 20);
        button.AddThemeColorOverride("icon_normal_color", UiStyle.Text);
        button.AddThemeColorOverride("icon_hover_color", Colors.White);
        button.AddThemeColorOverride("icon_pressed_color", UiStyle.Amber);
        button.AddThemeColorOverride("icon_hover_pressed_color", UiStyle.Amber);
        // Square, touching buttons: only the frame separates them.
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            var box = UiStyle.ButtonBox(state, radius: 0);
            box.ContentMarginLeft = box.ContentMarginRight = 4;
            button.AddThemeStyleboxOverride(state, box);
        }
        return button;
    }

    /// <summary>The button of <paramref name="window"/> (e.g. to dim it).</summary>
    public Button? ButtonOf(HudWindow window) => _buttons.GetValueOrDefault(window);
}
