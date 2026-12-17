namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What an item does. Lasers go into laser slots, shields and engines (speed generators) into generator slots,
/// rocket launchers, multi rocket launchers and mine layers each into their own slot.
/// </summary>
public enum ItemCategory : byte
{
    Laser = 1,
    Shield = 2,
    Engine = 3,
    RocketLauncher = 4,
    MultiLauncher = 5,
    MineLayer = 6,
    /// <summary>Extras: equipment used from the quick bar (the teleporter so far), in the ship's extra slots.</summary>
    Extra = 7,
}
