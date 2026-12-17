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

    // Shield generators: 20..39
    Shield1 = 20,
    Shield2 = 21,
    Shield3 = 22,
    Shield4 = 23,

    // Engines (speed generators): 40..59
    Engine1 = 40,
    Engine2 = 41,
    Engine3 = 42,

    // Rocket launchers: 60..79
    RocketLauncher1 = 60,
    RocketLauncher2 = 61,
    RocketLauncher3 = 62,

    // Multi rocket launchers: 80..99
    MultiLauncher1 = 80,
    MultiLauncher2 = 81,
    MultiLauncher3 = 82,

    // Mine layers: 100..119
    MineLayer1 = 100,
    MineLayer2 = 101,

    // Extras
    /// <summary>Takes the ship to its faction's nearer base (<see cref="HangarRules.TeleportDelayMs"/> after use).</summary>
    Teleporter = 120,
}
