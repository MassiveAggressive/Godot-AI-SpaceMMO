namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What an item does. Lasers and rocket launchers both go into weapon slots. 2, 3, 5, 6 and 7 were shield generators,
/// engines, multi rocket launchers, mine layers and extras: gone, never reused.
/// </summary>
public enum ItemCategory : byte
{
    Laser = 1,
    RocketLauncher = 4,
}
