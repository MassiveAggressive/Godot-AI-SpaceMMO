namespace SpaceMMO.Shared.Economy;

/// <summary>Kinds of equipment. Values are part of the protocol and of saved hangars: never renumber.</summary>
public enum ItemType : byte
{
    // Lasers: 1..19
    Laser1 = 1,
    Laser2 = 2,
    Laser3 = 3,
    /// <summary>Special (Eter).</summary>
    Laser4 = 4,
    // The numbers here are the order they came in, not their strength: that is the catalog's order.
    /// <summary>LZ-4.</summary>
    Laser5 = 5,
    /// <summary>LZ-5.</summary>
    Laser6 = 6,

    // 20..59 were the shield and speed generators: gone, never reused.

    // Rocket launchers: 60..79
    RocketLauncher1 = 60,
    RocketLauncher2 = 61,
    RocketLauncher3 = 62,
    /// <summary>RA-3.</summary>
    RocketLauncher4 = 63,
    /// <summary>RA-4.</summary>
    RocketLauncher5 = 64,

    // 80..119 were the multi rocket launchers and the mine layers: gone, never reused.

    // 120 was the teleporter: gone, never reused.

    // Mining lasers: 140..149, crystal cutters: 150..159
    MiningLaser1 = 140,
    MiningLaser2 = 141,
    MiningLaser3 = 142,
    MiningLaser4 = 143,
    CrystalCutter1 = 150,
    CrystalCutter2 = 151,
    CrystalCutter3 = 152,
}
