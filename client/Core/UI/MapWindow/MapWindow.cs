using Godot;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The map window (M): the <see cref="Minimap"/> of the current map; its title shows the map and the ship's
/// coordinates. Remembers whether it was open (open the first time). Resizing keeps the map's proportions, so the
/// map fills the window to its edges.
/// </summary>
[GlobalClass]
public partial class MapWindow : HudWindow
{
    [Export] public Minimap Minimap { get; set; } = null!;

    protected override Control AspectContent => Minimap;
    protected override float ContentAspect => WorldConfig.DefaultMapWidth / WorldConfig.DefaultMapHeight; // every map has this shape;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var caption = Minimap.Caption;
        if (caption != Title) SetTitle(caption);
    }
}
