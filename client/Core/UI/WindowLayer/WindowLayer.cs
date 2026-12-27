using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Settings;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Holds the HUD's windows (its <see cref="HudWindow"/> children) and does what concerns more than one of them, the
/// way EVE Online's windows behave:
/// <list type="bullet">
/// <item>Which window is active, and which are in front.</item>
/// <item>Dragging: a window goes exactly with the pointer. Near an edge of the screen or of a window beside it small
/// arrows show where it would catch (<see cref="WindowSnap"/>), and it does when let go; with Alt it stays where it is
/// dropped. With Shift the windows touching it come along.</item>
/// <item>Resizing from any edge or corner, with the same catching.</item>
/// <item>Ctrl+W closes the active window, Ctrl+Shift+W all of them but the locked and the always-on ones.</item>
/// <item>When the screen changes size every window keeps its place: at its edge, or in proportion.</item>
/// </list>
/// Drags are followed in <see cref="_Input"/>, not by the control pressed.
/// </summary>
[GlobalClass]
public partial class WindowLayer : Control
{
    /// <summary>A press has to move this far (px) to be a drag.</summary>
    private const float DragStart = 4f;
    /// <summary>A window with more than this share of it under others is brought to the front, not closed, by its key.</summary>
    private const float CoveredShare = 0.25f;

    private enum Drag { None, Move, Resize }

    private readonly List<WindowSnap.Mark> _marks = [];
    /// <summary>How far the dragged window or edge goes when let go, to where the arrows show.</summary>
    private Vector2 _catch;
    private Control _overlay = null!;
    private WindowMenu _menu = null!;
    private Drag _drag;
    private bool _moved;
    private Vector2 _from;
    private HudWindow? _dragged;
    /// <summary>The windows moved and where they were at the press; the dragged one first.</summary>
    private readonly List<(HudWindow Window, Rect2 Rect)> _moving = [];
    private Vector2I _side;
    private HudWindow? _hovered;

    /// <summary>The window the player used last: only it has a bright title and a line in the accent on top.</summary>
    public HudWindow? Active { get; private set; }

    public IEnumerable<HudWindow> Windows => GetChildren().OfType<HudWindow>().Where(window => !window.IsQueuedForDeletion());

    public override void _EnterTree()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        if (_overlay is not null) return;
        _overlay = new Control { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 1 };
        _overlay.Draw += DrawOverlay;
        AddChild(_overlay, false, InternalMode.Back);
        _overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _menu = new WindowMenu();
        AddChild(_menu, false, InternalMode.Back);
    }

    public override void _Ready()
    {
        foreach (var window in Windows) window.UpdateLook();
        Resized += () =>
        {
            foreach (var window in Windows) window.FitArea();
        };
    }

    // ---- Active window ----

    public void Activate(HudWindow? window)
    {
        if (Active == window) return;
        var before = Active;
        Active = window;
        if (before is not null && IsInstanceValid(before)) before.UpdateLook();
        window?.UpdateLook();
    }

    /// <summary>A window leaves for good (extra windows are freed when closed).</summary>
    public void Forget(HudWindow window)
    {
        if (Active == window) Active = null;
        if (_hovered == window) _hovered = null;
        if (_dragged == window) EndDrag(drop: false);
    }

    private static HudWindow? WindowOf(Node? node)
    {
        while (node is not null and not HudWindow) node = node.GetParent();
        return node as HudWindow;
    }

    /// <summary>The title buttons of the window under the pointer show.</summary>
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        var hovered = WindowOf(GetViewport().GuiGetHoveredControl());
        if (hovered == _hovered) return;
        var before = _hovered;
        _hovered = hovered;
        before?.UpdateLook();
        hovered?.UpdateLook();
    }

    public bool IsHovered(HudWindow window) => _hovered == window;

    /// <summary>Whether other windows lie over a good part of <paramref name="window"/>.</summary>
    public bool IsCovered(HudWindow window)
    {
        var rect = window.GetRect();
        var covered = 0f;
        foreach (var other in Windows)
            if (other.Visible && other.GetIndex() > window.GetIndex()) covered += rect.Intersection(other.GetRect()).Area;
        return covered > rect.Area * CoveredShare;
    }

    // ---- Dragging ----

    /// <summary>The title bar of <paramref name="window"/> was pressed: it moves with the pointer.</summary>
    public void PressTitle(HudWindow window, Vector2 at)
    {
        window.BringToFront();
        if (window.Pinned || window.IsMaximized) return;
        Begin(Drag.Move, window, at);
    }

    /// <summary>An edge or corner was pressed (<paramref name="side"/>: -1 left/top, 1 right/bottom, 0 neither).</summary>
    public void PressEdge(HudWindow window, Vector2I side, Vector2 at)
    {
        window.BringToFront();
        _side = side;
        Begin(Drag.Resize, window, at);
    }

    private void Begin(Drag drag, HudWindow window, Vector2 at)
    {
        _drag = drag;
        _dragged = window;
        _from = at;
        _moved = false;
        _moving.Clear();
        _moving.Add((window, window.GetRect()));
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree()) return;
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true } press:
                // A press anywhere on a window brings it to the front. The hovered control is the topmost one under
                // the mouse, so only the window really pressed rises. The event is not used up.
                if (press.ButtonIndex is not (MouseButton.Left or MouseButton.Right or MouseButton.Middle)) break;
                if (WindowOf(GetViewport().GuiGetHoveredControl()) is { } pressed) pressed.BringToFront();
                else Activate(null);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } release:
                EndDrag(drop: true, free: release.AltPressed);
                break;
            case InputEventMouseMotion motion when _drag != Drag.None:
                if ((motion.ButtonMask & MouseButtonMask.Left) == 0) EndDrag(drop: false); // let go outside the game
                else DragTo(motion.Position, free: motion.AltPressed, together: motion.ShiftPressed);
                break;
        }
    }

    private void DragTo(Vector2 pointer, bool free, bool together)
    {
        if (_dragged is not { } window) return;
        if (!_moved)
        {
            if (pointer.DistanceTo(_from) < DragStart) return;
            _moved = true;
            if (_drag == Drag.Move && together) AddTouching();
        }
        _marks.Clear();
        _catch = Vector2.Zero;
        switch (_drag)
        {
            case Drag.Move:
                MoveTo(window, pointer, free);
                break;
            case Drag.Resize:
                window.ResizeFrom(_side, _moving[0].Rect, pointer - _from);
                if (!free) CatchEdges(window);
                break;
        }
        _overlay.QueueRedraw();
    }

    private void MoveTo(HudWindow window, Vector2 pointer, bool free)
    {
        var start = _moving[0].Rect;
        var rect = start with { Position = start.Position + pointer - _from };
        // The windows moved together stay on screen together.
        var all = _moving.Skip(1).Aggregate(rect, (union, other) => union.Merge(other.Rect with { Position = other.Rect.Position + rect.Position - start.Position }));
        var shift = rect.Position - start.Position + WindowSnap.Inside(all, Size) - all.Position;
        foreach (var (moving, from) in _moving) moving.Position = (from.Position + shift).Round();
        if (!free) _catch = WindowSnap.Move(window.GetRect(), Others(), Size, _marks);
    }

    /// <summary>Which lines the dragged edges would catch.</summary>
    private void CatchEdges(HudWindow window)
    {
        var others = Others();
        for (var axis = 0; axis < 2; axis++)
            if (_side[axis] != 0) _catch[axis] = WindowSnap.Edge(_side[axis], axis, window.GetRect(), others, Size, _marks);
    }

    /// <summary>Let go: the window, or its dragged edges, go to where the arrows showed.</summary>
    private void Catch(Drag drag, HudWindow window)
    {
        if (_catch == Vector2.Zero) return;
        if (drag == Drag.Resize) window.ResizeFrom(_side, window.GetRect(), _catch);
        else
        {
            // All by the same way, so that those moved together stay together, and on screen.
            var all = _moving.Aggregate(window.GetRect(), (union, other) => union.Merge(other.Window.GetRect()));
            var shift = WindowSnap.Inside(all with { Position = all.Position + _catch }, Size) - all.Position;
            foreach (var (moving, _) in _moving) moving.Position = (moving.Position + shift).Round();
        }
    }

    private List<Rect2> Others() => Windows.Where(window => window.Visible && _moving.All(moving => moving.Window != window))
        .Select(window => window.GetRect()).ToList();

    /// <summary>The windows edge to edge with the dragged one, and those with them, come along (locked ones stay).</summary>
    private void AddTouching()
    {
        var left = Windows.Where(window => window.Visible && window != _dragged && !window.Pinned && !window.IsMaximized).ToList();
        for (var i = 0; i < _moving.Count; i++)
            foreach (var window in left.Where(window => WindowSnap.Touching(_moving[i].Rect, window.GetRect())).ToList())
            {
                _moving.Add((window, window.GetRect()));
                left.Remove(window);
            }
    }

    private void EndDrag(bool drop, bool free = false)
    {
        if (_drag == Drag.None) return;
        var (drag, window, moved) = (_drag, _dragged, _moved);
        _drag = Drag.None;
        _dragged = null;
        _marks.Clear();
        _overlay.QueueRedraw();
        if (moved && drop && !free && window is not null) Catch(drag, window);
        _catch = Vector2.Zero;
        if (moved)
            foreach (var (settled, _) in _moving)
                if (IsInstanceValid(settled)) settled.Settle();
        _moving.Clear();
    }

    private void DrawOverlay()
    {
        foreach (var mark in _marks)
        {
            // Dark around it, so that it shows over any content.
            _overlay.DrawPolyline(mark.Points, Colors.Black with { A = 0.6f }, 4f, antialiased: true);
            _overlay.DrawPolyline(mark.Points, UiStyle.Accent, 1.5f, antialiased: true);
        }
    }

    // ---- All windows ----

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.W, CtrlPressed: true, AltPressed: false } key) return;
        if (key.ShiftPressed) CloseAll();
        else (Active ?? Windows.Reverse().FirstOrDefault(window => window is { Visible: true, RememberOpen: false }))?.Close();
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Closes every window but the locked ones and the always-on panels (chat, map, ship, pilot).</summary>
    public void CloseAll()
    {
        foreach (var window in Windows.ToList())
            if (window is { IsOpen: true, RememberOpen: false } && !window.Pinned) window.Close();
    }

    /// <summary>Every window alone, where and as big as it was the first time.</summary>
    public void ResetAll()
    {
        foreach (var window in Windows.ToList()) window.ResetPlace();
    }

    /// <summary>Opens the menu a window or the bar fills in.</summary>
    public void OpenMenu(Vector2 at, Action<WindowMenu> fill)
    {
        fill(_menu.Renew());
        _menu.OpenAt(at);
    }
}
