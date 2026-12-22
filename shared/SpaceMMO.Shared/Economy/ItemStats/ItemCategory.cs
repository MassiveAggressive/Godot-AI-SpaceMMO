namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What an item does. Lasers go into laser slots, rocket launchers, multi rocket launchers and mine layers each into
/// their own slot. 2, 3 and 7 were shield generators, engines and extras: gone, never reused.
/// </summary>
public enum ItemCategory : byte
{
    Laser = 1,
    RocketLauncher = 4,
    MultiLauncher = 5,
    MineLayer = 6,
}
