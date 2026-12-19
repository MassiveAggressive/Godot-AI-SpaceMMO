using System;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// A window of the HUD, like a desktop window: a title bar with the window's icon and name on the left and a close
/// button on the right (the icon closes it too); dragging the title bar moves it, pressing anywhere on it brings it to
/// the front. The <see cref="WindowBar"/> in the top left corner opens and closes every window with its icon.
/// <list type="bullet">
/// <item><see cref="Resizable"/> windows are resized by dragging any edge or corner (the bottom right one shows a
/// triangle); the opposite edge or corner stays put, never below what the content needs; with
/// <see cref="KeepAspect"/> they keep their proportions (the map).</item>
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
    /// <summary>How far in from an edge (px) a press resizes the window from that edge...</summary>
    private const float EdgeSize = 5f;
    /// <summary>...and from a corner (both of its edges).</summary>
    private const float CornerSize = 10f;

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
    private Control? _resizeHandles;
    private bool _dragging;
    private Vector2 _dragOffset;
    private bool _resizing;
    private Vector2 _resizeFrom;
    private Rect2 _rectFrom;
    /// <summary>Which edges the drag moves: -1 the left/top one, 1 the right/bottom one, 0 neither.</summary>
    private Vector2I _resizeSide;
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
        // to the left, the hangar both ways); a resized window places itself (the edges dragged move, the others
        // stay), so it grows from its top left corner.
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
        if (_resizeHandles is not null) _resizeHandles.Visible = !_maximized;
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

    /// <summary>
    /// Handles along every edge and in every corner (invisible but for the bottom right triangle), each with its own
    /// cursor, that resize the window from there.
    /// </summary>
    private void AddGrip()
    {
        // The panel stretches the overlay over the whole window (its frame has no margins); the overlay lets the
        // mouse through everywhere but its handles, which sit on top of the content.
        _resizeHandles = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_resizeHandles);

        AddHandle(new Vector2I(-1, 0), CursorShape.Hsize);
        AddHandle(new Vector2I(1, 0), CursorShape.Hsize);
        AddHandle(new Vector2I(0, -1), CursorShape.Vsize);
        AddHandle(new Vector2I(0, 1), CursorShape.Vsize);
        AddHandle(new Vector2I(-1, -1), CursorShape.Fdiagsize);
        AddHandle(new Vector2I(1, -1), CursorShape.Bdiagsize);
        AddHandle(new Vector2I(-1, 1), CursorShape.Bdiagsize);
        AddHandle(new Vector2I(1, 1), CursorShape.Fdiagsize);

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
        _grip.GuiInput += @event => OnHandleInput(_grip, new Vector2I(1, 1), @event);
        _resizeHandles.AddChild(_grip);
        _grip.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _grip.OffsetLeft = -GripSize - 3;
        _grip.OffsetTop = -GripSize - 3;
        _grip.OffsetRight = -3;
        _grip.OffsetBottom = -3;
    }

    /// <summary>An invisible handle on the <paramref name="side"/> edge, or corner when both are set.</summary>
    private void AddHandle(Vector2I side, CursorShape cursor)
    {
        var handle = new Control { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = cursor };
        handle.GuiInput += @event => OnHandleInput(handle, side, @event);
        _resizeHandles!.AddChild(handle);
        // The top corners are as thin as the edges: the title bar's buttons sit right in them.
        var corner = side.X != 0 && side.Y != 0;
        var thickness = !corner ? EdgeSize : side.Y < 0 ? EdgeSize : CornerSize;
        // Anchors: an edge runs along its whole side (between the corners), a corner sits in its corner.
        handle.AnchorLeft = side.X > 0 ? 1 : 0;
        handle.AnchorRight = side.X < 0 ? 0 : 1;
        handle.AnchorTop = side.Y > 0 ? 1 : 0;
        handle.AnchorBottom = side.Y < 0 ? 0 : 1;
        var span = side.Y < 0 ? EdgeSize : CornerSize; // where the top or bottom edge starts and ends
        handle.OffsetLeft = side.X > 0 ? -thickness : side.X < 0 ? 0 : span;
        handle.OffsetRight = side.X < 0 ? thickness : side.X > 0 ? 0 : -span;
        handle.OffsetTop = side.Y > 0 ? -thickness : side.Y < 0 ? 0 : EdgeSize;
        handle.OffsetBottom = side.Y < 0 ? thickness : side.Y > 0 ? 0 : -CornerSize;
    }

    private void OnHandleInput(Control handle, Vector2I side, InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _resizing = button.Pressed && !_maximized;
                _resizeFrom = GetGlobalMousePosition();
                _rectFrom = new Rect2(Position, Size);
                _resizeSide = side;
                if (button.Pressed) MoveToFront();
                if (!button.Pressed && !_maximized)
                {
                    ClientSettings.SetPanelSize(Name, Size);
                    ClientSettings.SetWindowPosition(Name, Position);
                }
                handle.AcceptEvent();
                break;
            case InputEventMouseMotion when _resizing && _resizeSide == side:
                ResizeFrom(side, GetGlobalMousePosition() - _resizeFrom);
                handle.AcceptEvent();
                break;
        }
    }

    /// <summary>
    /// The edges on <paramref name="side"/> moved by <paramref name="delta"/> since the press: the window grows or
    /// shrinks there while the opposite edges stay where they were.
    /// </summary>
    private void ResizeFrom(Vector2I side, Vector2 delta)
    {
        var area = GetParentControl()?.Size ?? GetViewportRect().Size;
        if (area.X < 1 || area.Y < 1) return;
        var from = _rectFrom;
        var wanted = from.Size + new Vector2(side.X * delta.X, side.Y * delta.Y);
        // Room up to the screen's edge on the side that moves.
        var room = new Vector2(side.X < 0 ? from.End.X : area.X - from.Position.X,
            side.Y < 0 ? from.End.Y : area.Y - from.Position.Y);
        var size = FitSize(wanted, room, byHeight: side.X == 0);
        Size = size;
        Position = new Vector2(side.X < 0 ? from.End.X - size.X : from.Position.X,
            side.Y < 0 ? from.End.Y - size.Y : from.Position.Y);
    }

    /// <summary>
    /// Gives the window <paramref name="wanted"/> size as far as the content's minimum and the screen allow,
    /// keeping its proportions if it should; its top left corner stays put.
    /// </summary>
    private void ApplySize(Vector2 wanted)
    {
        var area = GetParentControl()?.Size ?? GetViewportRect().Size;
        if (area.X < 1 || area.Y < 1) return;
        var position = Position;
        Size = FitSize(wanted, area - Position, byHeight: false);
        Position = position; // whatever way the window grows
    }

    /// <summary>
    /// <paramref name="wanted"/> within the content's minimum and <paramref name="room"/>; with
    /// <see cref="KeepAspect"/>, in proportion, led by the height when <paramref name="byHeight"/> (the top or
    /// bottom edge was dragged), otherwise by the width.
    /// </summary>
    private Vector2 FitSize(Vector2 wanted, Vector2 room, bool byHeight)
    {
        var min = GetCombinedMinimumSize();
        var max = new Vector2(Mathf.Max(min.X, room.X), Mathf.Max(min.Y, room.Y));
        var width = Mathf.Clamp(wanted.X, min.X, max.X);
        var height = Mathf.Clamp(wanted.Y, min.Y, max.Y);
        if (KeepAspect && AspectContent is { } content && ContentAspect > 0)
        {
            // Everything around the content (frame, title bar) has a fixed size; only the content grows.
            var chrome = min - content.GetCombinedMinimumSize();
            if (byHeight) width = (height - chrome.Y) * ContentAspect + chrome.X;
            if (width > max.X) width = max.X;
            height = (width - chrome.X) / ContentAspect + chrome.Y;
            if (height > max.Y) (height, width) = (max.Y, (max.Y - chrome.Y) * ContentAspect + chrome.X);
            if (height < min.Y) (height, width) = (min.Y, (min.Y - chrome.Y) * ContentAspect + chrome.X);
        }
        else if (KeepAspect && _aspect > 0)
        {
            if (byHeight) width = Mathf.Min(height * _aspect, max.X);
            height = width / _aspect;
            if (height > max.Y) (height, width) = (max.Y, max.Y * _aspect);
            if (height < min.Y) (height, width) = (min.Y, min.Y * _aspect);
            width = Mathf.Max(width, min.X);
        }
        return new Vector2(width, height);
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
