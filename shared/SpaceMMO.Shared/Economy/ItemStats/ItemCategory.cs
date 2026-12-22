namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What an item does. Lasers, rocket launchers and mining tools all go into weapon slots. 2, 3, 5, 6 and 7 were shield generators,
/// engines, multi rocket launchers, mine layers and extras: gone, never reused.
/// </summary>
public enum ItemCategory : byte
{
    Laser = 1,
    RocketLauncher = 4,
    /// <summary>A mining tool for ore.</summary>
    MiningLaser = 8,
    /// <summary>A mining tool for crystals.</summary>
    CrystalCutter = 9,
}
