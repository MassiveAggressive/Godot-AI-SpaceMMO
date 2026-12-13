using System;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// A window of the HUD, like a desktop window: a title bar with the window's icon and name on the left and a close
/// button on the right; dragging the title bar moves it, pressing anywhere on it brings it to the front. The
/// <see cref="WindowBar"/> in the top left corner opens and closes every window with its icon.
/// <para>
/// The scene's root is the window and has one child, <c>Frame</c> (a <see cref="VBoxContainer"/>); the title bar is
/// put on top of it, the content goes below. Where the player dragged a window is remembered
/// (<see cref="ClientSettings.WindowPosition"/>), and with <see cref="RememberOpen"/> whether it was open too.
/// Windows stay inside the screen.
/// </para>
/// </summary>
[GlobalClass]
public partial class HudWindow : PanelContainer
{
    private const float TitleHeight = 30f;

    [Export] public string Title { get; set; } = "";
    /// <summary>Icon name in <c>Assets/Icons</c> (see <see cref="UiStyle.Icon"/>).</summary>
    [Export] public string IconName { get; set; } = "";
    /// <summary>The keyboard shortcut, shown in tooltips ("H").</summary>
    [Export] public string ShortcutText { get; set; } = "";
    /// <summary>Keep whether the window is open between games (chat, map); others start closed.</summary>
    [Export] public bool RememberOpen { get; set; }
    /// <summary>Whether a window that remembers its state is open the first time.</summary>
    [Export] public bool OpenByDefault { get; set; }
    [Export(PropertyHint.Range, "0,1")] public float BackgroundAlpha { get; set; } = 0.95f;

    /// <summary>The window opened or closed.</summary>
    public event Action<bool>? OpenChanged;

    protected VBoxContainer Frame { get; private set; } = null!;
    private Label _titleLabel = null!;
    private Control _titleBar = null!;
    private bool _dragging;
    private Vector2 _dragOffset;

    public bool IsOpen => Visible;

    /// <summary>Title and shortcut, as tooltips show them ("Hangar (H)").</summary>
    public string TitleWithShortcut => ShortcutText.Length > 0 ? $"{Title} ({ShortcutText})" : Title;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiStyle.WindowFrame(BackgroundAlpha));
        MouseFilter = MouseFilterEnum.Stop;
        Frame = GetNode<VBoxContainer>("Frame");
        Frame.AddThemeConstantOverride("separation", 0);
        _titleBar = BuildTitleBar();
        Frame.AddChild(_titleBar);
        Frame.MoveChild(_titleBar, 0);

        Visible = RememberOpen && ClientSettings.WindowOpen(Name, OpenByDefault);
        if (ClientSettings.WindowPosition(Name) is { } saved) Position = saved;
        GetViewport().SizeChanged += OnViewportResized;
        CallDeferred(MethodName.KeepOnScreen);
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= OnViewportResized;

    /// <summary>Changes the title (e.g. the map window shows the map's name).</summary>
    public void SetTitle(string title)
    {
        Title = title;
        if (_titleLabel is not null) _titleLabel.Text = title;
    }

    public void Toggle()
    {
        if (Visible) Close();
        else Open();
    }

    public void Open()
    {
        var wasOpen = Visible;
        Visible = true;
        MoveToFront();
        KeepOnScreen();
        OnOpened();
        if (wasOpen) return;
        if (RememberOpen) ClientSettings.SetWindowOpen(Name, true);
        OpenChanged?.Invoke(true);
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        _dragging = false;
        GetViewport()?.GuiReleaseFocus();
        OnClosed();
        if (RememberOpen) ClientSettings.SetWindowOpen(Name, false);
        OpenChanged?.Invoke(false);
    }

    /// <summary>Called on every <see cref="Open"/> (also when already open): refresh the content.</summary>
    protected virtual void OnOpened()
    {
    }

    protected virtual void OnClosed()
    {
    }

    public override void _Input(InputEvent @event)
    {
        // A press anywhere on the window brings it to the front. The hovered control is the topmost one under the
        // mouse, so only the window that was really pressed rises. The event is not used up.
        if (!Visible || @event is not InputEventMouseButton { Pressed: true }) return;
        var hovered = GetViewport().GuiGetHoveredControl();
        if (hovered is not null && (hovered == this || IsAncestorOf(hovered)) && GetIndex() != GetParent().GetChildCount() - 1)
            MoveToFront();
    }

    private Control BuildTitleBar()
    {
        var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, TitleHeight), MouseFilter = MouseFilterEnum.Stop };
        bar.AddThemeStyleboxOverride("panel", UiStyle.TitleBar(Mathf.Min(1f, BackgroundAlpha + 0.05f)));
        bar.MouseDefaultCursorShape = CursorShape.Move;
        bar.GuiInput += OnTitleBarInput;

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        bar.AddChild(row);

        if (UiStyle.Icon(IconName) is { } icon)
            row.AddChild(new TextureRect
            {
                Texture = icon,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(18, 18),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Modulate = UiStyle.Heading,
                MouseFilter = MouseFilterEnum.Ignore,
            });

        _titleLabel = new Label
        {
            Text = Title,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _titleLabel.AddThemeColorOverride("font_color", UiStyle.Heading);
        _titleLabel.AddThemeFontSizeOverride("font_size", 15);
        row.AddChild(_titleLabel);

        var close = new Button
        {
            Text = "✕",
            FocusMode = FocusModeEnum.None,
            Flat = true,
            CustomMinimumSize = new Vector2(TitleHeight - 4, TitleHeight - 6),
            TooltipText = ShortcutText.Length > 0 ? $"Kapat ({ShortcutText})" : "Kapat",
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        close.AddThemeFontSizeOverride("font_size", 14);
        close.AddThemeColorOverride("font_hover_color", UiStyle.Bad);
        close.Pressed += Close;
        row.AddChild(close);
        return bar;
    }

    private void OnTitleBarInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _dragging = button.Pressed;
                _dragOffset = GetGlobalMousePosition() - GlobalPosition;
                if (!button.Pressed) ClientSettings.SetWindowPosition(Name, Position);
                _titleBar.AcceptEvent();
                break;
            case InputEventMouseMotion when _dragging:
                GlobalPosition = GetGlobalMousePosition() - _dragOffset;
                KeepOnScreen();
                _titleBar.AcceptEvent();
                break;
        }
    }

    private void OnViewportResized() => CallDeferred(MethodName.KeepOnScreen);

    /// <summary>Moves the window back inside its parent (the screen) if any part is outside.</summary>
    private void KeepOnScreen()
    {
        if (GetParentControl() is not { } parent) return;
        var area = parent.Size;
        if (area.X < 1 || area.Y < 1) return; // not laid out yet
        var size = Size;
        Position = new Vector2(
            Mathf.Clamp(Position.X, 0, Mathf.Max(0, area.X - size.X)),
            Mathf.Clamp(Position.Y, 0, Mathf.Max(0, area.Y - size.Y)));
    }
}
