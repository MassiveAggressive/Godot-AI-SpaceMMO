using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star system window (Y): every map and how they are linked (<see cref="StarSystemMap"/>), with the current
/// map lit. The chart inside zooms and moves on its own; the window is sized freely.
/// </summary>
[GlobalClass]
public partial class StarSystemWindow : HudWindow
{
    [Export] public StarSystemMap Map { get; set; } = null!;
}
