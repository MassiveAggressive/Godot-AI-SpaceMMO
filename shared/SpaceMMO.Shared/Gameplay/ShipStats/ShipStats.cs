namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// Values of a ship. Distances in meters, speed in m/s, times in milliseconds.
/// <para>
/// For player ships the catalog holds the bare hull (its own hull, shield and speed; no laser damage) with its slots and price;
/// <see cref="Economy.LoadoutMath"/> adds what is equipped. NPC-only values (aggression, credits) are zero for
/// player ships. <see cref="XpReward"/>: XP for killing an NPC, and for every ship what fighting it is worth to skills
/// (<see cref="Progression.SkillCatalog.DamageShare"/>; a player's ship about as much as the NPCs of its class). <see cref="EterReward"/> is paid only on maps of tier 5 and beyond. <see cref="ShieldAbsorb"/>: the
/// share of each hit the shield takes while it has points left.
/// <see cref="Cargo"/>: how many units of raw materials a player ship holds. <see cref="MiningBonus"/>: how much more its mining tools
/// bring (a share; mining ships only). <see cref="Power"/>, <see cref="Cpu"/>: what a player ship has to feed the items fitted to
/// it (<see cref="Economy.Fitting"/>). <see cref="DroneBays"/>, <see cref="PetBay"/>: how many drones may be put with a player
/// ship, and whether a pet may; weak ships take neither.
/// </para>
/// </summary>
public sealed record ShipStats(
    string Name,
    int MaxHull,
    int MaxShield,
    float Speed,
    int LaserDamageMin,
    int LaserDamageMax,
    float LaserRange,
    int FireIntervalMs,
    float HitChance,
    bool Aggressive = false,
    float AggroRadius = 0f,
    int XpReward = 0,
    int CreditReward = 0,
    int WeaponSlots = 0,
    long Price = 0,
    int EterReward = 0,
    float ShieldAbsorb = Combat.CombatMath.DefaultShieldAbsorb,
    int Cargo = 0,
    float MiningBonus = 0f,
    int Power = 0,
    int Cpu = 0,
    int DroneBays = 0,
    bool PetBay = false)
{
    /// <summary>Slots of one kind.</summary>
    public int SlotsOf(Economy.SlotKind kind) => kind == Economy.SlotKind.Weapon ? WeaponSlots : 0;

    /// <summary>Whether drones or a pet may be put with the ship.</summary>
    public bool CarriesHelpers => DroneBays > 0 || PetBay;
}
