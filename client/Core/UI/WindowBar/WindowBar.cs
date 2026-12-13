using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The row of icon buttons in the top left corner: one per <see cref="HudWindow"/>, side by side. A button opens or
/// closes its window and stays lit while the window is open; its tooltip names the window and its shortcut. The
/// buttons do what the keyboard shortcuts do, so touch screens need no keys.
/// </summary>
[GlobalClass]
public partial class WindowBar : PanelContainer
{
    private const float ButtonSize = 42f;

    private readonly Dictionary<HudWindow, Button> _buttons = new();
    private HBoxContainer _row = null!;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiStyle.Box(UiStyle.WindowBack with { A = 0.8f },
            UiStyle.Edge with { A = 0.6f }, radius: 4, marginX: 5, marginY: 5));
        _row = new HBoxContainer();
        _row.AddThemeConstantOverride("separation", 4);
        AddChild(_row);
    }

    /// <summary>Adds a button for every window, in this order.</summary>
    public void Setup(params HudWindow[] windows)
    {
        foreach (var window in windows)
        {
            var button = new Button
            {
                ToggleMode = true,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(ButtonSize, ButtonSize),
                Icon = UiStyle.Icon(window.IconName),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                TooltipText = window.TitleWithShortcut,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            button.AddThemeConstantOverride("icon_max_width", 26);
            button.AddThemeColorOverride("icon_normal_color", UiStyle.Text);
            button.AddThemeColorOverride("icon_hover_color", Colors.White);
            button.AddThemeColorOverride("icon_pressed_color", UiStyle.Amber);
            button.AddThemeColorOverride("icon_hover_pressed_color", UiStyle.Amber);
            button.SetPressedNoSignal(window.IsOpen);
            button.Pressed += window.Toggle;
            window.OpenChanged += open => button.SetPressedNoSignal(open);
            _row.AddChild(button);
            _buttons[window] = button;
        }
    }

    /// <summary>The button of <paramref name="window"/> (e.g. to dim it).</summary>
    public Button? ButtonOf(HudWindow window) => _buttons.GetValueOrDefault(window);
}
