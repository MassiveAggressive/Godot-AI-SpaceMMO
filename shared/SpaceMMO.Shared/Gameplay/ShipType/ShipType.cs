namespace SpaceMMO.Shared.Gameplay;

/// <summary>Kind of hull, for players and NPCs alike. Values are part of the protocol and of saved hangars.</summary>
public enum ShipType : byte
{
    // Player ships: 1..99
    Starter = 1,
    Lancer = 2,
    Bastion = 3,

    // NPCs: 100..199
    Drifter = 100,
    Marauder = 101,
    Skitter = 102,
    Hornet = 103,
    Brute = 104,
    Warden = 105,
    Ravager = 106,
    Colossus = 107,
}
