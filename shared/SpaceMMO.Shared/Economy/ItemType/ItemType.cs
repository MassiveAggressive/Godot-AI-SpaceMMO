namespace SpaceMMO.Shared.Economy;

/// <summary>Kinds of equipment. Values are part of the protocol and of saved hangars: never renumber.</summary>
public enum ItemType : byte
{
    // Lasers: 1..19
    Laser1 = 1,
    Laser2 = 2,
    Laser3 = 3,

    // Shield generators: 20..39
    Shield1 = 20,
    Shield2 = 21,
    Shield3 = 22,

    // Engines (speed generators): 40..59
    Engine1 = 40,
    Engine2 = 41,

    // Rocket launchers: 60..79
    RocketLauncher1 = 60,
    RocketLauncher2 = 61,

    // Multi rocket launchers: 80..99
    MultiLauncher1 = 80,
    MultiLauncher2 = 81,
}
