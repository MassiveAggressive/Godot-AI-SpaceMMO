using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Windows that share one place, as tabs: the title bar shows a tab for each open member and one member's content is
/// seen at a time (<see cref="Shown"/>). A window on its own is a stack of one, so everything that belongs to the
/// place rather than the content is here: whether it is locked, see-through, folded up or fills the screen. Closed members keep
/// their tab's place and come back to it when opened.
/// </summary>
public sealed class WindowStack
{
    public WindowStack(HudWindow window)
    {
        Members.Add(window);
        Shown = window;
    }

    /// <summary>In the order of their tabs, closed ones too.</summary>
    public List<HudWindow> Members { get; } = [];
    /// <summary>The member whose place is the stack's; it is seen if it is open.</summary>
    public HudWindow Shown { get; set; }

    public IEnumerable<HudWindow> Open => Members.Where(window => window.IsOpen);
    public int OpenCount => Members.Count(window => window.IsOpen);
    public bool IsOpen => Shown.IsOpen;

    /// <summary>Cannot be moved, resized or joined, and stays when all windows are closed.</summary>
    public bool Pinned { get; set; }
    /// <summary>The background lets most of space through.</summary>
    public bool Light { get; set; }
    /// <summary>Only the title bar is there.</summary>
    public bool Collapsed { get; set; }
    /// <summary>How tall the window is when not folded up.</summary>
    public float FullHeight { get; set; }
    public bool Maximized { get; set; }
    /// <summary>Where the window goes back to when it no longer fills the screen.</summary>
    public Rect2 Restore { get; set; }

    /// <summary>The place can be sized if any open member can.</summary>
    public bool Resizable => Shown.Resizable || Open.Any(window => window.Resizable);

    /// <summary>What every open member's content needs.</summary>
    public Vector2 MinimumSize => Open.Aggregate(Shown.GetCombinedMinimumSize(), (size, window) => size.Max(window.GetCombinedMinimumSize()));

    public Rect2 Rect => new(Shown.Position, Shown.Size);
}
