using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The left part of a window's title bar: its icon and name. Dragging it moves the window (<see cref="WindowLayer"/>
/// does the dragging), a double press folds it up, a right press opens its menu.
/// </summary>
public partial class WindowTitle : Control
{
    private const float Pad = 8f;
    private const float Gap = 5f;

    private readonly HudWindow _window;

    public WindowTitle(HudWindow window)
    {
        _window = window;
        MouseFilter = MouseFilterEnum.Stop;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ClipContents = true;
    }

    private float IconSize => _window.Compact ? 13f : 15f;
    private int FontSize => _window.Compact ? 12 : 14;

    /// <summary>Room for the icon at least; the name is cut short.</summary>
    public override Vector2 _GetMinimumSize() => new(IconSize + 2 * Pad, 0);

    public override void _Draw()
    {
        var color = _window.WantsAttention ? UiStyle.Amber : _window.IsActive ? UiStyle.Heading : UiStyle.TextDim;
        if (UiStyle.Icon(_window.IconName) is { } icon)
            DrawTextureRect(icon, new Rect2(Pad, Mathf.Round((Size.Y - IconSize) / 2), IconSize, IconSize), false, color);
        var x = Pad + IconSize + Gap;
        var room = Size.X - x - 2;
        if (room < 10) return;
        var font = UiStyle.Font;
        var y = Mathf.Round((Size.Y - font.GetHeight(FontSize)) / 2 + font.GetAscent(FontSize));
        DrawString(font, new Vector2(x, y), _window.Title, HorizontalAlignment.Left, room, FontSize, color);
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                if (press.DoubleClick) _window.ToggleCollapsed();
                else _window.Layer.PressTitle(_window, press.GlobalPosition);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } press:
                _window.OpenMenu(press.GlobalPosition);
                break;
            default:
                return; // the wheel is the window's
        }
        AcceptEvent();
    }
}
