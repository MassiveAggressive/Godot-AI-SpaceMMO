namespace SpaceMMO.Shared.Economy;

/// <summary>Ammunition of every kind. Values are part of the protocol and of saved hangars: never renumber.</summary>
public enum AmmoType : byte
{
    // Laser ammunition: 1..19
    Standard = 1,
    Dense = 2,
    Plasma = 3,

    // Rockets of the rocket launcher: 20..39
    Rocket1 = 20,
    Rocket2 = 21,
    Rocket3 = 22,

    // Rockets of the multi rocket launcher: 40..59
    Salvo1 = 40,
    Salvo2 = 41,
    Salvo3 = 42,

    // Mines: 60..79
    BlastMine = 60,
    SlowMine = 61,
}
