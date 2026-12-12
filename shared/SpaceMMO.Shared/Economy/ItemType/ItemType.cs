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

    // Engines: 40..59
    Engine1 = 40,
    Engine2 = 41,
}
