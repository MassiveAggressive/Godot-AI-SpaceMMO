namespace SpaceMMO.Shared.Gameplay;

/// <summary>Kind of hull, for players and NPCs alike. Values are part of the protocol and of saved hangars.</summary>
public enum ShipType : byte
{
    // Player ships: 1..99
    Starter = 1,
    Lancer = 2,
    Bastion = 3,
    /// <summary>A pilot's pet (Economy.PetCatalog): not bought as a ship, flies with one.</summary>
    Pet = 50,

    // NPCs: 100..199
    Drifter = 100,
    Marauder = 101,
    Skitter = 102,
    Hornet = 103,
    Brute = 104,
    Warden = 105,
    Ravager = 106,
    Colossus = 107,

    // Bosses: the kind's value + 20 (ShipCatalog.BossOffset); everywhere, a few per map.
    BossDrifter = 120,
    BossMarauder = 121,
    BossSkitter = 122,
    BossHornet = 123,
    BossBrute = 124,
    BossWarden = 125,
    BossRavager = 126,
    BossColossus = 127,

    // Ubers: the kind's value + 40 (ShipCatalog.UberOffset); only on map 4-2.
    UberDrifter = 140,
    UberMarauder = 141,
    UberSkitter = 142,
    UberHornet = 143,
    UberBrute = 144,
    UberWarden = 145,
    UberRavager = 146,
    UberColossus = 147,
}
