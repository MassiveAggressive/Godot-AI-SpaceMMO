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

    // 20..59 were the shield and speed generators: gone, never reused.

    // Rocket launchers: 60..79
    RocketLauncher1 = 60,
    RocketLauncher2 = 61,
    RocketLauncher3 = 62,

    // 80..119 were the multi rocket launchers and the mine layers: gone, never reused.

    // 120 was the teleporter: gone, never reused.
}
