using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The map window (M): the <see cref="Minimap"/> of the current map; its title shows the map and the ship's
/// coordinates. Remembers whether it was open (open the first time).
/// </summary>
[GlobalClass]
public partial class MapWindow : HudWindow
{
    [Export] public Minimap Minimap { get; set; } = null!;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var caption = Minimap.Caption;
        if (caption != Title) SetTitle(caption);
    }
}
