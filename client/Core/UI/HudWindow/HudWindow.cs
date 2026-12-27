using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// A window of the HUD that behaves like EVE Online's: a title bar with the window's icon and name on the left and, while
/// the window is active or under the mouse, small buttons on the right (menu, fold up, full screen, close). Dragging
/// the title bar moves the window, pressing anywhere on it brings it to the front, a double press on the title folds it
/// up to its title bar. The <see cref="WindowBar"/> along the left edge opens and closes every window with its icon.
/// <list type="bullet">
/// <item>Windows live in a <see cref="WindowLayer"/>, which moves and resizes them (catching on each other's and the
/// screen's edges) and joins them: windows dropped on each other's title bar share a place as tabs
/// (<see cref="WindowStack"/>).</item>
/// <item><see cref="Resizable"/> windows are resized by dragging any edge or corner (the cursor shows where); the
/// opposite edge or corner stays put, never below what the content needs; with
/// <see cref="KeepAspect"/> they keep their proportions (the map; such a window stays alone).</item>
/// <item><see cref="Maximizable"/> windows have a button that fills the screen with them and puts them back.</item>
/// <item><see cref="Compact"/> windows have a lower title bar (small always-on panels).</item>
/// <item>The menu (its button, or a right press on the title) locks the window in place, makes its background see-through, takes it out of a
/// stack and puts it back where it was the first time.</item>
/// </list>
/// <para>
/// The scene's root is the window and has one child, <c>Frame</c> (a <see cref="VBoxContainer"/>); the title bar is
/// put on top of it, the content goes below. Where the player put a window, its size and how it is set are
/// remembered (<see cref="ClientSettings"/>), and with <see cref="RememberOpen"/> whether it was open too. Windows
/// stay inside the screen. A window behind another tab of its stack is open but not <c>Visible</c>; its content is
/// refreshed (<see cref="OnOpened"/>) when it shows again.
/// </para>
/// </summary>
[GlobalClass]
public partial class HudWindow : PanelContainer
{
    /// <summary>How far in from an edge (px) a press resizes the window from that edge...</summary>
    private const float EdgeSize = 5f;
    /// <summary>...and from a corner (both of its edges).</summary>
    private const float CornerSize = 10f;
    /// <summary>A see-through window's background, as a share of its usual opacity.</summary>
    private const float LightShare = 0.4f;
    /// <summary>A window this near (px) to the bottom of the screen folds down to it.</summary>
    private const float KeepsBottom = 12f;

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
    public event Action? ShortcutChanged;
    /// <summary>Keep whether the window is open between games (chat, map); others start closed.</summary>
    [Export] public bool RememberOpen { get; set; }
    /// <summary>Whether a window that remembers its state is open the first time.</summary>
    [Export] public bool OpenByDefault { get; set; }
    [Export(PropertyHint.Range, "0,1")] public float BackgroundAlpha { get; set; } = 0.97f;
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
    private Control _titleBar = null!;
    private Button? _maximizeButton;
    private Button _closeButton = null!;
    private HBoxContainer _buttons = null!;
    private Control _resizeHandles = null!;
    private float _aspect;
    private Vector2 _contentMinimum;
    private readonly List<Control> _folded = [];
    /// <summary>The place the player (or the scene) chose, and how big the screen was then; screen changes start from it.</summary>
    private Rect2 _home;
    private Vector2 _homeArea;
    private Rect2 _defaultPlace;
    private Vector2 _defaultArea;
    private bool _placed;

    /// <summary>The place this window has, alone or with others as tabs.</summary>
    public WindowStack Stack { get; set; } = null!;
    public WindowLayer Layer { get; private set; } = null!;
    public WindowTabs Tabs { get; private set; } = null!;

    /// <summary>Open, though maybe behind another tab of its stack (then it is not <c>Visible</c>).</summary>
    public bool IsOpen { get; private set; }
    public bool IsMaximized => Stack.Maximized;
    public bool IsActive => Layer.Active == this;
    /// <summary>Something happened in it that the player has not seen (<see cref="CallAttention"/>).</summary>
    public bool WantsAttention { get; private set; }
    /// <summary>The window wants attention, or was looked at.</summary>
    public event Action? AttentionChanged;
    /// <summary>Whether it can share a place with others: not one that keeps its proportions.</summary>
    public bool CanStack => !KeepAspect;

    public float TitleHeight => Compact ? 20f : 26f;

    /// <summary>With <see cref="KeepAspect"/>: the part of the window that keeps <see cref="ContentAspect"/>.</summary>
    protected virtual Control? AspectContent => null;
    /// <summary>Width to height ratio of <see cref="AspectContent"/>.</summary>
    protected virtual float ContentAspect => 0f;

    /// <summary>Title and shortcut, as tooltips show them ("Hangar (H)").</summary>
    public string TitleWithShortcut => ShortcutText.Length > 0 ? $"{Title} ({ShortcutText})" : Title;

    public override void _Ready()
    {
        Layer = GetParent<WindowLayer>();
        Stack = new WindowStack(this)
        {
            Pinned = ClientSettings.WindowFlag(Name, "pinned"),
            Light = ClientSettings.WindowFlag(Name, "light"),
        };
        MouseFilter = MouseFilterEnum.Stop;
        Frame = GetNode<VBoxContainer>("Frame");
        Frame.AddThemeConstantOverride("separation", 0);
        _titleBar = BuildTitleBar();
        Frame.AddChild(_titleBar);
        Frame.MoveChild(_titleBar, 0);
        AddResizeHandles();

        IsOpen = RememberOpen && ClientSettings.WindowOpen(Name, OpenByDefault);
        Visible = IsOpen;
        ClientSettings.WindowOpacityChanged += UpdateFrame;
        TreeExiting += () =>
        {
            ClientSettings.WindowOpacityChanged -= UpdateFrame;
            Layer.Forget(this);
        };
        UpdateFrame();
        CallDeferred(MethodName.FinishLayout);
    }

    /// <summary>The line on top of the active window.</summary>
    public override void _Draw()
    {
        if (IsActive) DrawRect(new Rect2(0, 0, Size.X, 1), UiStyle.Accent);
    }

    public void BringToFront()
    {
        MoveToFront();
        Layer.Activate(this);
    }

    private void UpdateFrame() =>
        AddThemeStyleboxOverride("panel", UiStyle.WindowFrame(BackgroundAlpha * ClientSettings.WindowOpacityPercent / 100f * (Stack.Light ? LightShare : 1f)));

    /// <summary>The title bar, the frame and the handles as the window's state wants them.</summary>
    public void UpdateLook()
    {
        // The buttons keep their room, so the title does not jump when they come and go.
        _buttons.Modulate = IsActive || Layer.IsHovered(this) ? Colors.White : Colors.Transparent;
        if (_maximizeButton is not null)
        {
            _maximizeButton.Icon = UiStyle.Icon(Stack.Maximized ? "Restore" : "Maximize");
            _maximizeButton.TooltipText = Stack.Maximized ? "Eski boyutuna getir" : "Tam ekran";
        }
        _titleBar.MouseDefaultCursorShape = Stack.Pinned || Stack.Maximized ? CursorShape.Arrow : CursorShape.Move;
        Tabs.MouseDefaultCursorShape = _titleBar.MouseDefaultCursorShape;
        _resizeHandles.Visible = Stack.Resizable && !Stack.Pinned && !Stack.Maximized && !Stack.Collapsed;
        UpdateFrame();
        Tabs.Refresh();
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        // A maximized window whose content needed more room for a moment (while laying out) grew past the screen;
        // controls never shrink back by themselves, so fit it again.
        if (what == NotificationResized && Stack is { Maximized: true } && Layer is not null && Size != Layer.Size)
            CallDeferred(MethodName.FillScreen);
    }

    /// <summary>Once laid out: the place the scene gives it is the default one, then the remembered place and size.</summary>
    private void FinishLayout()
    {
        // The scenes anchor windows to a side or the centre and let them grow that way; here they are placed by
        // their top left corner, and FitArea keeps them at their edge when the screen changes.
        SetAnchorsPreset(LayoutPreset.TopLeft);
        GrowHorizontal = GrowDirection.End;
        GrowVertical = GrowDirection.End;
        if (Size.Y > 0) _aspect = Size.X / Size.Y;
        if (KeepAspect) ApplySize(Size);
        KeepOnScreen();
        (_defaultPlace, _defaultArea) = (GetRect(), Layer.Size);
        (_home, _homeArea) = (_defaultPlace, _defaultArea);
        if (ClientSettings.WindowPosition(Name) is { } position)
        {
            _home = new Rect2(position, ClientSettings.PanelSize(Name) ?? Size);
            _homeArea = ClientSettings.WindowArea(Name) ?? Layer.Size;
        }
        else if (Resizable && ClientSettings.PanelSize(Name) is { } size) _home.Size = size;
        _placed = true;
        FitArea();
        if (IsOpen && Visible && ClientSettings.WindowFlag(Name, "collapsed")) ToggleCollapsed();
        UpdateLook();
    }

    // ---- Place ----

    /// <summary>Puts the window where it belongs in the layer as big as it is now.</summary>
    public void FitArea()
    {
        if (!_placed || Layer.Size.X < 1 || Layer.Size.Y < 1) return;
        if (Stack.Maximized)
        {
            FillScreen();
            return;
        }
        var stretch = Stack.Resizable && !KeepAspect;
        var home = Stack.Resizable ? _home : _home with { Size = GetCombinedMinimumSize() };
        TakePlace(WindowSnap.Adapt(home, _homeArea, Layer.Size, stretch));
    }

    /// <summary>Moves the window to <paramref name="place"/>, as far as its content and the screen allow.</summary>
    public void TakePlace(Rect2 place)
    {
        Position = place.Position;
        if (Stack.Collapsed) Stack.FullHeight = place.Size.Y;
        else ApplySize(place.Size);
        KeepOnScreen();
    }

    /// <summary>The player let go of the window: this is its place now, and that of the tabs it shares it with.</summary>
    public void Settle()
    {
        var place = new Rect2(Position, Stack.Collapsed ? new Vector2(Size.X, Stack.FullHeight) : Size);
        foreach (var member in Stack.Members)
        {
            (member._home, member._homeArea) = (place, Layer.Size);
            ClientSettings.SetWindowPlace(member.Name, place, Layer.Size);
        }
    }

    /// <summary>Out of its stack, over <paramref name="place"/>: as big as that if it can be sized, else as its content.</summary>
    public void PlaceAlone(Rect2 place)
    {
        if (!Resizable) place.Size = Vector2.Zero;
        TakePlace(place);
        Visible = IsOpen;
        if (IsOpen) OnOpened();
        UpdateLook();
        Settle();
    }

    /// <summary>Alone, unlocked, where and as big as it was the first time.</summary>
    public void ResetPlace()
    {
        Expand();
        if (Stack.Maximized) ToggleMaximized();
        Layer.Detach(this);
        Stack.Light = false;
        Stack.Pinned = false;
        SaveFlags();
        (_home, _homeArea) = (_defaultPlace, _defaultArea);
        ClientSettings.ForgetWindowPlace(Name);
        FitArea();
        UpdateLook();
    }

    private void SaveFlags()
    {
        foreach (var member in Stack.Members)
        {
            ClientSettings.SetWindowFlag(member.Name, "pinned", Stack.Pinned);
            ClientSettings.SetWindowFlag(member.Name, "light", Stack.Light);
        }
    }

    /// <summary>Changes the title (e.g. the map window shows the map's name).</summary>
    public void SetTitle(string title)
    {
        if (Title == title) return;
        Title = title;
        foreach (var member in Stack.Members) member.Tabs.Refresh(); // the tab bars of the others show it too
    }

    /// <summary>
    /// What the window's key and icon do: opens it, or closes it if it can be seen; one folded up, behind another tab
    /// or under other windows comes to the front instead.
    /// </summary>
    public void Toggle()
    {
        if (!Visible || Stack.Collapsed || Layer.IsCovered(this)) Open();
        else Close();
    }

    public void Open()
    {
        var wasOpen = IsOpen;
        IsOpen = true;
        Reveal();
        BringToFront();
        if (wasOpen) return;
        if (RememberOpen) ClientSettings.SetWindowOpen(Name, true);
        UpdateStack();
        OpenChanged?.Invoke(true);
    }

    /// <summary>Shows this window's content in its stack's place, unfolded.</summary>
    public void Reveal()
    {
        var before = Stack.Shown;
        before.Expand();
        if (before != this)
        {
            var place = Stack.Rect;
            if (before.Visible) before.Hidden();
            Stack.Shown = this;
            Visible = true;
            if (Stack.Maximized) FillScreen();
            else TakePlace(place);
        }
        else
        {
            Visible = true;
            if (!Stack.Resizable && !Stack.Maximized) ResetSize(); // as small as the content: it may have needed more before
            KeepOnScreen();
        }
        if (WantsAttention)
        {
            WantsAttention = false;
            AttentionChanged?.Invoke();
        }
        OnOpened();
        UpdateStack();
    }

    private void Hidden()
    {
        Visible = false;
        GetViewport()?.GuiReleaseFocus();
        OnClosed();
    }

    private void UpdateStack()
    {
        foreach (var member in Stack.Members) member.UpdateLook();
    }

    public void Close()
    {
        if (!IsOpen) return;
        Expand();
        if (Stack.Maximized && Stack.OpenCount == 1) ToggleMaximized();
        IsOpen = false;
        var wasShown = Visible;
        if (wasShown) Hidden();
        if (IsActive) Layer.Activate(null);
        // The tab beside it takes its place.
        if (wasShown && Stack.Members.Skip(Stack.Members.IndexOf(this)).Concat(Stack.Members).FirstOrDefault(member => member.IsOpen) is { } next)
        {
            next.Reveal();
            next.BringToFront();
        }
        UpdateStack();
        if (RememberOpen) ClientSettings.SetWindowOpen(Name, false);
        OpenChanged?.Invoke(false);
    }

    /// <summary>Something happened in the window: unless the player is looking at it, its icon in the bar and its tab light up until it is opened.</summary>
    public void CallAttention()
    {
        if (Visible && !Stack.Collapsed || WantsAttention) return;
        WantsAttention = true;
        UpdateStack();
        AttentionChanged?.Invoke();
    }

    /// <summary>Folds the window up to its title bar, or unfolds it. One at the bottom of the screen folds down to it.</summary>
    public void ToggleCollapsed()
    {
        if (Stack.Collapsed)
        {
            Expand();
            return;
        }
        if (Stack.Maximized) ToggleMaximized();
        Stack.FullHeight = Size.Y;
        Stack.Collapsed = true;
        _contentMinimum = CustomMinimumSize;
        foreach (var child in Frame.GetChildren())
            if (child is Control { Visible: true } content && content != _titleBar)
            {
                content.Visible = false;
                _folded.Add(content);
            }
        CustomMinimumSize = new Vector2(Mathf.Max(_contentMinimum.X, Compact ? 0f : 160f), 0);
        var bottom = Position.Y + Size.Y;
        var atBottom = bottom >= Layer.Size.Y - KeepsBottom;
        Size = new Vector2(Size.X, TitleHeight);
        if (atBottom) Position = new Vector2(Position.X, bottom - Size.Y);
        if (RememberOpen) ClientSettings.SetWindowFlag(Name, "collapsed", true);
        GetViewport().GuiReleaseFocus();
        UpdateLook();
    }

    /// <summary>Unfolds the window, if it was folded up.</summary>
    public void Expand()
    {
        if (!Stack.Collapsed) return;
        if (Stack.Shown != this)
        {
            Stack.Shown.Expand();
            return;
        }
        Stack.Collapsed = false;
        foreach (var content in _folded) content.Visible = true;
        _folded.Clear();
        CustomMinimumSize = _contentMinimum;
        var bottom = Position.Y + Size.Y;
        var atBottom = bottom >= Layer.Size.Y - KeepsBottom;
        Size = Stack.Resizable ? new Vector2(Size.X, Stack.FullHeight) : new Vector2(Size.X, 0);
        if (atBottom) Position = new Vector2(Position.X, bottom - Size.Y);
        KeepOnScreen();
        if (RememberOpen) ClientSettings.SetWindowFlag(Name, "collapsed", false);
        UpdateLook();
    }

    /// <summary>Fills the screen with the window, or puts it back where and as big as it was.</summary>
    public void ToggleMaximized()
    {
        if (Stack.Maximized)
        {
            Stack.Maximized = false;
            TakePlace(Stack.Restore);
        }
        else
        {
            if (!Maximizable) return;
            Expand();
            Stack.Restore = Stack.Rect;
            Stack.Maximized = true;
            FillScreen();
        }
        UpdateStack();
    }

    /// <summary>The window's menu: how it sits on the screen, leaving its stack, closing.</summary>
    public void OpenMenu(Vector2 at) => Layer.OpenMenu(at, menu =>
    {
        menu.Check("Kilitle", Stack.Pinned, () =>
        {
            Stack.Pinned = !Stack.Pinned;
            SaveFlags();
            UpdateStack();
        });
        menu.Check("Saydam zemin", Stack.Light, () =>
        {
            Stack.Light = !Stack.Light;
            SaveFlags();
            UpdateStack();
        });
        menu.AddSeparator();
        menu.Item(Stack.Collapsed ? "Aç" : "Katla", ToggleCollapsed);
        if (Maximizable || Stack.Maximized) menu.Item(Stack.Maximized ? "Eski boyutuna getir" : "Tam ekran", ToggleMaximized);
        menu.Item("Yerini ve boyutunu sıfırla", ResetPlace);
        if (Stack.OpenCount > 1) menu.Item("Sekmeden ayır", () =>
        {
            Layer.Detach(this);
            Position += new Vector2(24, 24);
            KeepOnScreen();
            Settle();
            BringToFront();
        });
        menu.AddSeparator();
        menu.Item(ShortcutText.Length > 0 ? $"Kapat ({ShortcutText})" : "Kapat", Close);
        if (Stack.OpenCount > 1) menu.Item("Bütün sekmeleri kapat", () =>
        {
            foreach (var member in Stack.Open.ToList()) member.Close();
        });
    });

    /// <summary>Called whenever the content comes into view (also on <see cref="Open"/> when already open): refresh it.</summary>
    protected virtual void OnOpened()
    {
    }

    /// <summary>The content is out of view: closed, or behind another tab.</summary>
    protected virtual void OnClosed()
    {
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
        bar.AddThemeStyleboxOverride("panel", UiStyle.TitleBar());

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 0);
        bar.AddChild(row);
        Tabs = new WindowTabs(this);
        row.AddChild(Tabs);

        _buttons = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _buttons.AddThemeConstantOverride("separation", 0);
        row.AddChild(_buttons);
        var size = Compact ? 10f : 12f;
        Button menu = null!;
        menu = AddTitleButton("More", "Pencere menüsü", size, () => OpenMenu(menu.GetGlobalRect().Position + new Vector2(0, TitleHeight)));
        if (!Compact) AddTitleButton("Collapse", "Katla (başlığa çift bas)", size, ToggleCollapsed);
        if (Maximizable) _maximizeButton = AddTitleButton("Maximize", "Tam ekran", size, ToggleMaximized);
        _closeButton = AddTitleButton("Close", CloseTooltip, size + 1, Close);
        _closeButton.AddThemeColorOverride("icon_hover_color", UiStyle.Bad);
        return bar;
    }

    private string CloseTooltip => ShortcutText.Length > 0 ? $"Kapat ({ShortcutText})" : "Kapat";

    private void UpdateShortcutTooltips()
    {
        if (_closeButton is not null) _closeButton.TooltipText = CloseTooltip;
    }

    private Button AddTitleButton(string icon, string tooltip, float size, Action pressed)
    {
        var button = TitleButton(UiStyle.Icon(icon)!, tooltip, size);
        button.Pressed += pressed;
        _buttons.AddChild(button);
        return button;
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
        button.AddThemeColorOverride("icon_normal_color", UiStyle.TextDim);
        button.AddThemeColorOverride("icon_hover_color", Colors.White);
        button.AddThemeColorOverride("icon_pressed_color", UiStyle.Accent);
        return button;
    }

    /// <summary>
    /// Invisible handles along every edge and in every corner, each with its own cursor, that resize the window from
    /// there.
    /// </summary>
    private void AddResizeHandles()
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
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
        Layer.PressEdge(this, side, press.GlobalPosition);
        handle.AcceptEvent();
    }

    /// <summary>
    /// The edges on <paramref name="side"/> moved by <paramref name="delta"/> since the press, when the window was at
    /// <paramref name="from"/>: it grows or shrinks there while the opposite edges stay where they were.
    /// </summary>
    public void ResizeFrom(Vector2I side, Rect2 from, Vector2 delta)
    {
        var area = Layer.Size;
        if (area.X < 1 || area.Y < 1) return;
        var wanted = from.Size + new Vector2(side.X * delta.X, side.Y * delta.Y);
        // Room up to the screen's edge on the side that moves.
        var room = new Vector2(side.X < 0 ? from.End.X : area.X - from.Position.X,
            side.Y < 0 ? from.End.Y : area.Y - from.Position.Y);
        var size = FitSize(wanted, room, byHeight: side.X == 0).Round();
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
        var area = Layer.Size;
        if (area.X < 1 || area.Y < 1) return;
        var position = Position;
        // A place too near the far edge moves in (KeepOnScreen) rather than squeezing the window.
        Size = FitSize(wanted, area, byHeight: false);
        Position = position; // whatever way the window grows
    }

    /// <summary>
    /// <paramref name="wanted"/> within the content's minimum and <paramref name="room"/>; with
    /// <see cref="KeepAspect"/>, in proportion, led by the height when <paramref name="byHeight"/> (the top or
    /// bottom edge was dragged), otherwise by the width.
    /// </summary>
    private Vector2 FitSize(Vector2 wanted, Vector2 room, bool byHeight)
    {
        var min = Stack.MinimumSize;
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
        if (!Stack.Maximized) return;
        Position = Vector2.Zero;
        Size = Layer.Size;
    }

    /// <summary>Moves the window back inside the layer if any part is outside.</summary>
    private void KeepOnScreen()
    {
        if (Layer.Size.X < 1 || Layer.Size.Y < 1) return; // not laid out yet
        Position = WindowSnap.Inside(GetRect(), Layer.Size).Round();
    }
}
