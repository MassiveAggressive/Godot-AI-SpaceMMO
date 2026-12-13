namespace SpaceMMO.Shared.Economy;

/// <summary>Laser ammunition and rockets. Values are part of the protocol and of saved hangars: never renumber.</summary>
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
}
