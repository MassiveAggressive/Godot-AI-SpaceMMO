namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// Base values of a ship type. Distances in meters, speed in m/s, times in milliseconds.
/// NPC-only values (aggression, rewards) are zero for player ships. Upgrades (Phase 5) will build on these.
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
    int CreditReward = 0);
