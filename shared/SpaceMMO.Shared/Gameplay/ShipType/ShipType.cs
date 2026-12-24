namespace SpaceMMO.Shared.Gameplay;

/// <summary>Kind of hull, for players and NPCs alike. Values are part of the protocol and of saved hangars.</summary>
public enum ShipType : byte
{
    // Player ships: 1..99
    Starter = 1,
    Lancer = 2,
    Bastion = 3,
    Falcon = 4,
    Titan = 5,
    Admiral = 6,
    /// <summary>Mining ships, a line of their own: few weapons, a big hold.</summary>
    Mole = 10,
    Mule = 11,
    Mammoth = 12,
    /// <summary>A pilot's pet (Economy.PetCatalog): not bought as a ship, flies with one.</summary>
    Pet = 50,

    // NPCs: 100..119
    Ikarus = 100,
    Hermes = 101,
    Spartakus = 102,
    Atalanta = 103,
    Atlas = 104,
    Attila = 105,
    Athena = 106,
    Leonidas = 107,
    Fenrir = 108,
    Ymir = 109,
    Kybele = 110,
    Korybant = 111,
    Maya = 112,
    // Pirates: only on the pirate maps (5-1 .. 5-6), without bosses or ubers.
    Korsar = 113,
    Turgut = 114,
    Barbaros = 115,

    // Bosses: the kind's value + 20 (ShipCatalog.BossOffset); everywhere, a few per map.
    BossIkarus = 120,
    BossHermes = 121,
    BossSpartakus = 122,
    BossAtalanta = 123,
    BossAtlas = 124,
    BossAttila = 125,
    BossAthena = 126,
    BossLeonidas = 127,
    BossFenrir = 128,
    BossYmir = 129,
    BossKybele = 130,
    BossKorybant = 131,
    BossMaya = 132,

    // Ubers: the kind's value + 40 (ShipCatalog.UberOffset); only on map 4-5.
    UberIkarus = 140,
    UberHermes = 141,
    UberSpartakus = 142,
    UberAtalanta = 143,
    UberAtlas = 144,
    UberAttila = 145,
    UberAthena = 146,
    UberLeonidas = 147,
    UberFenrir = 148,
    UberYmir = 149,
    UberKybele = 150,
    UberKorybant = 151,
    UberMaya = 152,
}
