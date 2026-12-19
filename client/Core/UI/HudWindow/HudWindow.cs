using System;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// A window of the HUD, like a desktop window: a title bar with the window's icon and name on the left and a close
/// button on the right (the icon closes it too); dragging the title bar moves it, pressing anywhere on it brings it to
/// the front. The <see cref="WindowBar"/> in the top left corner opens and closes every window with its icon.
/// <list type="bullet">
/// <item><see cref="Resizable"/> windows have a triangle in the bottom right corner to drag their size (never below
/// what the content needs); with <see cref="KeepAspect"/> they keep their proportions (the map).</item>
/// <item><see cref="Maximizable"/> windows have a button (and a double press on the title bar) that fills the
/// screen with them and puts them back.</item>
/// <item><see cref="Compact"/> windows have a lower title bar (small always-on panels).</item>
/// </list>
/// <para>
/// The scene's root is the window and has one child, <c>Frame</c> (a <see cref="VBoxContainer"/>); the title bar is
/// put on top of it, the content goes below. Where the player dragged a window and the size given to it are
/// remembered (<see cref="ClientSettings"/>), and with <see cref="RememberOpen"/> whether it was open too. Windows
/// stay inside the screen.
/// </para>
/// </summary>
[GlobalClass]
public partial class HudWindow : PanelContainer
{
    private const float GripSize = 16f;

    [Export] public string Title { get; set; } = "";
    /// <summary>Icon name in <c>Assets/Icons</c> (see <see cref="UiStyle.Icon"/>).</summary>
    [Export] public string IconName { get; set; } = "";
    /// <summary>The keyboard shortcut, shown in tooltips ("H"). The HUD sets it from the player's keys.</summary>
    [Export]
    public string ShortcutText
    {
        get => _shortcutText;
        set
        {
            if (_shortcutText == value) return;
            _shortcutText = value;
            UpdateShortcutTooltips();
            ShortcutChanged?.Invoke();
        }
    }

    private string _shortcutText = "";

    /// <summary>The shortcut changed (the player gave the window another key).</summary>
    public event System.Action? ShortcutChanged;
    /// <summary>Keep whether the window is open between games (chat, map); others start closed.</summary>
    [Export] public bool RememberOpen { get; set; }
    /// <summary>Whether a window that remembers its state is open the first time.</summary>
    [Export] public bool OpenByDefault { get; set; }
    [Export(PropertyHint.Range, "0,1")] public float BackgroundAlpha { get; set; } = 0.95f;
    [Export] public bool Resizable { get; set; }
    /// <summary>
    /// Resizing keeps the proportions: those of <see cref="AspectContent"/> if the window names one (the map keeps
    /// the map's, so it fills the window without gaps), otherwise the window's first width to height ratio.
    /// </summary>
    [Export] public bool KeepAspect { get; set; }
    [Export] public bool Maximizable { get; set; }
    [Export] public bool Compact { get; set; }

    /// <summary>The window opened or closed.</summary>
    public event Action<bool>? OpenChanged;

    protected VBoxContainer Frame { get; private set; } = null!;
    private Label _titleLabel = null!;
    private Control _titleBar = null!;
    private Button? _maximizeButton;
    private Button? _iconButton;
    private Button? _closeButton;
    private TextureRect? _grip;
    private bool _dragging;
    private Vector2 _dragOffset;
    private bool _resizing;
    private Vector2 _resizeFrom;
    private Vector2 _sizeFrom;
    private float _aspect;
    private bool _maximized;
    private Rect2 _restoreRect;

    public bool IsOpen => Visible;
    public bool IsMaximized => _maximized;

    private float TitleHeight => Compact ? 19f : 23f;

    /// <summary>With <see cref="KeepAspect"/>: the part of the window that keeps <see cref="ContentAspect"/>.</summary>
    protected virtual Control? AspectContent => null;
    /// <summary>Width to height ratio of <see cref="AspectContent"/>.</summary>
    protected virtual float ContentAspect => 0f;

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
        if (Resizable) AddGrip();

        Visible = RememberOpen && ClientSettings.WindowOpen(Name, OpenByDefault);
        if (ClientSettings.WindowPosition(Name) is { } saved) Position = saved;
        GetViewport().SizeChanged += OnViewportResized;
        CallDeferred(MethodName.FinishLayout);
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= OnViewportResized;

    public override void _Notification(int what)
    {
        // A maximized window whose content needed more room for a moment (while laying out) grew past the screen;
        // controls never shrink back by themselves, so fit it again.
        if (what == NotificationResized && _maximized && GetParentControl() is { } parent && Size != parent.Size)
            CallDeferred(MethodName.FillScreen);
    }

    /// <summary>Once laid out: the proportions to keep, the remembered size, and back inside the screen.</summary>
    private void FinishLayout()
    {
        // The scenes anchor windows to a side or the centre and let them grow that way (the chat upwards, the map
        // to the left, the hangar both ways); a window resized with its grip must only change its bottom right
        // corner, the one under the mouse.
        if (Resizable)
        {
            GrowHorizontal = GrowDirection.End;
            GrowVertical = GrowDirection.End;
        }
        if (Size.Y > 0) _aspect = Size.X / Size.Y;
        if (Resizable && ClientSettings.PanelSize(Name) is { } size) ApplySize(size);
        else if (KeepAspect) ApplySize(Size);
        KeepOnScreen();
    }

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
        if (!Resizable && !_maximized) ResetSize(); // as small as the content: it may have needed more before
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
        _resizing = false;
        GetViewport()?.GuiReleaseFocus();
        OnClosed();
        if (RememberOpen) ClientSettings.SetWindowOpen(Name, false);
        OpenChanged?.Invoke(false);
    }

    /// <summary>Fills the screen with the window, or puts it back where and as big as it was.</summary>
    public void ToggleMaximized()
    {
        if (!Maximizable) return;
        if (_maximized)
        {
            _maximized = false;
            Position = _restoreRect.Position;
            ApplySize(_restoreRect.Size);
        }
        else
        {
            _restoreRect = new Rect2(Position, Size);
            _maximized = true;
            FillScreen();
        }
        if (_grip is not null) _grip.Visible = !_maximized;
        if (_maximizeButton is not null)
        {
            _maximizeButton.Icon = UiStyle.Icon(_maximized ? "Restore" : "Maximize");
            _maximizeButton.TooltipText = _maximized ? "Eski boyutuna getir" : "Tam ekran";
        }
        KeepOnScreen();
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

    public override void _GuiInput(InputEvent @event)
    {
        // Scrolling over the window (e.g. a list already at its end) stays with the window.
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown
                or MouseButton.WheelLeft or MouseButton.WheelRight })
            AcceptEvent();
    }

    private Control BuildTitleBar()
    {
        var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, TitleHeight), MouseFilter = MouseFilterEnum.Stop };
        bar.AddThemeStyleboxOverride("panel", UiStyle.TitleBar(Mathf.Min(1f, BackgroundAlpha + 0.05f)));
        bar.MouseDefaultCursorShape = CursorShape.Move;
        bar.GuiInput += OnTitleBarInput;

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", Compact ? 4 : 6);
        bar.AddChild(row);

        var iconSize = Compact ? 14f : 17f;
        if (UiStyle.Icon(IconName) is { } icon)
        {
            var iconButton = TitleButton(icon, CloseTooltip, iconSize);
            _iconButton = iconButton;
            iconButton.AddThemeColorOverride("icon_normal_color", UiStyle.Heading);
            iconButton.Pressed += Close;
            row.AddChild(iconButton);
        }

        _titleLabel = new Label
        {
            Text = Title,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _titleLabel.AddThemeColorOverride("font_color", UiStyle.Heading);
        _titleLabel.AddThemeFontSizeOverride("font_size", Compact ? 12 : 14);
        row.AddChild(_titleLabel);

        if (Maximizable && UiStyle.Icon("Maximize") is { } maximize)
        {
            _maximizeButton = TitleButton(maximize, "Tam ekran", iconSize - 4);
            _maximizeButton.Pressed += ToggleMaximized;
            row.AddChild(_maximizeButton);
        }

        var close = new Button
        {
            Text = "✕",
            FocusMode = FocusModeEnum.None,
            Flat = true,
            CustomMinimumSize = new Vector2(TitleHeight, TitleHeight - 2),
            TooltipText = CloseTooltip,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        _closeButton = close;
        close.AddThemeFontSizeOverride("font_size", Compact ? 11 : 13);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
            close.AddThemeStyleboxOverride(state, new StyleBoxEmpty()); // the theme's margins would make the bar taller
        close.AddThemeColorOverride("font_hover_color", UiStyle.Bad);
        close.Pressed += Close;
        row.AddChild(close);
        return bar;
    }

    private string CloseTooltip => ShortcutText.Length > 0 ? $"Kapat ({ShortcutText})" : "Kapat";

    private void UpdateShortcutTooltips()
    {
        if (_iconButton is not null) _iconButton.TooltipText = CloseTooltip;
        if (_closeButton is not null) _closeButton.TooltipText = CloseTooltip;
    }

    private Button TitleButton(Texture2D icon, string tooltip, float iconSize)
    {
        var button = new Button
        {
            Icon = icon,
            Flat = true,
            ExpandIcon = true,
            FocusMode = FocusModeEnum.None,
            IconAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(iconSize + 6, TitleHeight - 2),
            TooltipText = tooltip,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        button.AddThemeConstantOverride("icon_max_width", (int)iconSize);
        // No frame and no margins: the theme's button margins would squeeze the icon to nothing.
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        button.AddThemeColorOverride("icon_hover_color", Colors.White);
        button.AddThemeColorOverride("icon_pressed_color", UiStyle.Amber);
        return button;
    }

    private void OnTitleBarInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true }
                when Maximizable:
                _dragging = false;
                ToggleMaximized();
                _titleBar.AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _dragging = button.Pressed && !_maximized;
                _dragOffset = GetGlobalMousePosition() - GlobalPosition;
                if (!button.Pressed && !_maximized) ClientSettings.SetWindowPosition(Name, Position);
                _titleBar.AcceptEvent();
                break;
            case InputEventMouseMotion when _dragging:
                GlobalPosition = GetGlobalMousePosition() - _dragOffset;
                KeepOnScreen();
                _titleBar.AcceptEvent();
                break;
        }
    }

    private void AddGrip()
    {
        _grip = new TextureRect
        {
            Texture = UiStyle.Icon("ResizeGrip"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Modulate = UiStyle.Edge.Lightened(0.25f),
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.Fdiagsize,
            TooltipText = KeepAspect ? "Boyutlandır (oran korunur)" : "Boyutlandır",
        };
        _grip.GuiInput += OnGripInput;
        // The panel stretches its children over itself, so the grip sits in a plain overlay that lets the mouse
        // through everywhere else, anchored to its bottom right corner.
        var overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(overlay);
        overlay.AddChild(_grip);
        _grip.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _grip.OffsetLeft = -GripSize - 2;
        _grip.OffsetTop = -GripSize - 2;
        _grip.OffsetRight = -2;
        _grip.OffsetBottom = -2;
    }

    private void OnGripInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _resizing = button.Pressed && !_maximized;
                _resizeFrom = GetGlobalMousePosition();
                _sizeFrom = Size;
                if (!button.Pressed && !_maximized) ClientSettings.SetPanelSize(Name, Size);
                _grip!.AcceptEvent();
                break;
            case InputEventMouseMotion when _resizing:
                ApplySize(_sizeFrom + GetGlobalMousePosition() - _resizeFrom);
                _grip!.AcceptEvent();
                break;
        }
    }

    /// <summary>
    /// Gives the window <paramref name="wanted"/> size as far as the content's minimum and the screen allow,
    /// keeping its proportions if it should.
    /// </summary>
    private void ApplySize(Vector2 wanted)
    {
        var min = GetCombinedMinimumSize();
        var area = GetParentControl()?.Size ?? GetViewportRect().Size;
        if (area.X < 1 || area.Y < 1) return;
        var max = new Vector2(Mathf.Max(min.X, area.X - Position.X), Mathf.Max(min.Y, area.Y - Position.Y));
        var width = Mathf.Clamp(wanted.X, min.X, max.X);
        var height = Mathf.Clamp(wanted.Y, min.Y, max.Y);
        if (KeepAspect && AspectContent is { } content && ContentAspect > 0)
        {
            // Everything around the content (frame, title bar) has a fixed size; only the content grows.
            var chrome = min - content.GetCombinedMinimumSize();
            height = (width - chrome.X) / ContentAspect + chrome.Y;
            if (height > max.Y) (height, width) = (max.Y, (max.Y - chrome.Y) * ContentAspect + chrome.X);
            if (height < min.Y) (height, width) = (min.Y, (min.Y - chrome.Y) * ContentAspect + chrome.X);
        }
        else if (KeepAspect && _aspect > 0)
        {
            height = width / _aspect;
            if (height > max.Y) (height, width) = (max.Y, max.Y * _aspect);
            if (height < min.Y) (height, width) = (min.Y, min.Y * _aspect);
            width = Mathf.Max(width, min.X);
        }
        var position = Position;
        Size = new Vector2(width, height);
        Position = position; // the top left corner stays put whatever way the window grows
    }

    private void FillScreen()
    {
        if (GetParentControl() is not { } parent) return;
        Position = Vector2.Zero;
        Size = parent.Size;
    }

    private void OnViewportResized() => CallDeferred(MethodName.AfterViewportResized);

    private void AfterViewportResized()
    {
        if (_maximized) FillScreen();
        KeepOnScreen();
    }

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
