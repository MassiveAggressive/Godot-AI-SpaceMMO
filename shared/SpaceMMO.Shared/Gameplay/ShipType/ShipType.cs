namespace SpaceMMO.Shared.Gameplay;

/// <summary>Kind of hull, for players and NPCs alike. Values are part of the protocol.</summary>
public enum ShipType : byte
{
    // Player ships: 1..99
    Starter = 1,

    // NPCs: 100..199
    Drifter = 100,
    Marauder = 101,
}
