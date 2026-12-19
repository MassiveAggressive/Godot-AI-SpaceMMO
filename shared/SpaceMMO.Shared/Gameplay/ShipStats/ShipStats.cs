namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// Values of a ship. Distances in meters, speed in m/s, times in milliseconds.
/// <para>
/// For player ships the catalog holds the bare hull (no laser damage, no shield) with its slots and price;
/// <see cref="Economy.LoadoutMath"/> adds what is equipped. NPC-only values (aggression, rewards) are zero for
/// player ships. <see cref="EterReward"/> is paid only on maps of tier 5 and beyond. <see cref="ShieldAbsorb"/>: the
/// share of each hit the shield takes while it has points left (a player's comes from its shield generators).
/// <see cref="Cargo"/>: how many units of raw materials a player ship holds.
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
    int LaserSlots = 0,
    int GeneratorSlots = 0,
    long Price = 0,
    int RocketLauncherSlots = 0,
    int MultiLauncherSlots = 0,
    int EterReward = 0,
    int MineLayerSlots = 0,
    int ExtraSlots = 0,
    float ShieldAbsorb = Combat.CombatMath.DefaultShieldAbsorb,
    int Cargo = 0)
{
    /// <summary>Slots of one kind.</summary>
    public int SlotsOf(Economy.SlotKind kind) => kind switch
    {
        Economy.SlotKind.Laser => LaserSlots,
        Economy.SlotKind.Generator => GeneratorSlots,
        Economy.SlotKind.RocketLauncher => RocketLauncherSlots,
        Economy.SlotKind.MultiLauncher => MultiLauncherSlots,
        Economy.SlotKind.MineLayer => MineLayerSlots,
        Economy.SlotKind.Extra => ExtraSlots,
        _ => 0,
    };
}
