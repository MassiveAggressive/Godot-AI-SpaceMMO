using System;
using System.Collections.Generic;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// A right-press menu whose lines each do something: filled anew with <see cref="Item"/> and <see cref="Check"/>
/// every time, then opened at a point of the screen (<see cref="OpenAt"/>).
/// </summary>
public partial class WindowMenu : PopupMenu
{
    private readonly Dictionary<long, Action> _actions = [];

    public WindowMenu()
    {
        IdPressed += id => _actions.GetValueOrDefault(id)?.Invoke();
    }

    /// <summary>Empties the menu, to be filled again.</summary>
    public WindowMenu Renew()
    {
        Clear();
        _actions.Clear();
        return this;
    }

    public void Item(string text, Action action, bool enabled = true, string icon = "")
    {
        AddItem(text, Add(action));
        var index = ItemCount - 1;
        SetItemDisabled(index, !enabled);
        if (icon.Length == 0) return;
        SetItemIcon(index, UiStyle.Icon(icon));
        SetItemIconMaxWidth(index, 16);
    }

    public void Check(string text, bool on, Action action)
    {
        AddCheckItem(text, Add(action));
        SetItemChecked(ItemCount - 1, on);
    }

    private int Add(Action action)
    {
        _actions[_actions.Count] = action;
        return _actions.Count - 1;
    }

    /// <summary>Opens at a point of the interface, moved so that all of it is on screen.</summary>
    public void OpenAt(Vector2 at)
    {
        ResetSize();
        var screen = GetParent<Control>().GetViewportRect().Size;
        var size = (Vector2)GetContentsMinimumSize();
        Popup(new Rect2I((Vector2I)WindowSnap.Inside(new Rect2(at, size), screen), Vector2I.Zero));
    }
}
