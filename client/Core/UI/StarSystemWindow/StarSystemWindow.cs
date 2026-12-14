using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The star system window (Y): every map and how they are linked (<see cref="StarSystemMap"/>), with the current
/// map lit. Resizing keeps the drawing's proportions.
/// </summary>
[GlobalClass]
public partial class StarSystemWindow : HudWindow
{
    [Export] public StarSystemMap Map { get; set; } = null!;

    protected override Control AspectContent => Map;
    protected override float ContentAspect => StarSystemMap.Aspect;
}
