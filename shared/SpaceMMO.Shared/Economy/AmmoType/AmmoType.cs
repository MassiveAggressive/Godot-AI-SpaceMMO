namespace SpaceMMO.Shared.Economy;

/// <summary>Ammunition of every kind. Values are part of the protocol and of saved hangars: never renumber.</summary>
public enum AmmoType : byte
{
    // Laser ammunition: 1..19
    Standard = 1,
    Dense = 2,
    Plasma = 3,

    // Rockets: 20..39
    Rocket1 = 20,
    Rocket2 = 21,
    Rocket3 = 22,

    // Gone (salvo rockets, mines): never reused. The names stay because hangars saved before name them.
    Salvo1 = 40,
    Salvo2 = 41,
    Salvo3 = 42,
    BlastMine = 60,
    SlowMine = 61,
}
