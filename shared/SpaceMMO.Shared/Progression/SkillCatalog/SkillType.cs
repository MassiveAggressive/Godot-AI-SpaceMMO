namespace SpaceMMO.Shared.Progression;

/// <summary>A skill (<see cref="SkillCatalog"/>). Stored by name in saved hangars: never rename or reuse a value.</summary>
public enum SkillType : byte
{
    // 1..6 were the skills bought with points (accuracy, yield, engineering): gone, never reused.

    Laser = 10,
    Launcher = 11,
    Shield = 12,
    /// <summary>Gone (with <see cref="Navigation"/>); the names stay so that hangars saved with them can be read.</summary>
    Engine = 13,
    Navigation = 14,
    DroneControl = 15,
    PetControl = 16,
    Looting = 17,
    Mining = 18,
    Production = 19,

    // Support skills: 20..29
    FireControl = 20,
    Marksman = 21,
    Guidance = 22,
    QuickLoading = 23,
    ShieldManagement = 24,
    HullStrength = 25,
    RockMining = 26,
    CrystalCutting = 27,

    // Flying a ship model: 30..49
    ShipStarter = 30,
    ShipLancer = 31,
    ShipBastion = 32,
    ShipFalcon = 33,
    ShipTitan = 34,
    ShipAdmiral = 35,
    ShipMole = 40,
    ShipMule = 41,
    ShipMammoth = 42,

    // Drone models: 50..59
    DroneSpark = 50,
    DroneSentinel = 51,
    DroneGuardian = 52,

    // Support skills of production: 60..69
    Refining = 60,
    MassProduction = 61,
    Research = 62,
}
