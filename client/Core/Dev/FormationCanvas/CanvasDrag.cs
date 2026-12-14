namespace SpaceMMO.Client.Dev;

/// <summary>What a mouse drag on the formation editor's board is doing.</summary>
public enum CanvasDrag
{
    None,
    /// <summary>Moving, turning or scaling the selected drones (<see cref="FormationTool"/>).</summary>
    Drones,
    /// <summary>Drawing a box to select the drones in it.</summary>
    Box,
    /// <summary>Moving the view.</summary>
    Pan,
    /// <summary>Moving the free pivot point.</summary>
    Point,
}
