namespace SpaceMMO.Shared.World;

/// <summary>Which of a map's two towers. Part of the protocol: never renumber.</summary>
public enum TowerSide : byte
{
    /// <summary>In the top left corner; where a warp to a planet or moon goes unless the pilot picks a tower.</summary>
    Left = 0,
    /// <summary>In the bottom right corner.</summary>
    Right = 1,
}
