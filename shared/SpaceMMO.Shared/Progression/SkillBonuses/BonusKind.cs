namespace SpaceMMO.Shared.Progression;

/// <summary>What the levels of a skill improve (<see cref="SkillBonuses"/>).</summary>
public enum BonusKind : byte
{
    LaserDamage = 1,
    /// <summary>Laser misses that become hits.</summary>
    LaserMisses = 2,
    LaserRange = 3,
    RocketDamage = 4,
    /// <summary>Rocket misses that become hits.</summary>
    RocketMisses = 5,
    /// <summary>How much faster the launchers load.</summary>
    LoadSpeed = 6,
    Shield = 7,
    ShieldRegen = 8,
    /// <summary>How much earlier the shield starts to regenerate.</summary>
    RegenStart = 9,
    Hull = 10,
    Speed = 11,
    // 12 was the wait at gates (navigation skill): gone
    /// <summary>More units in creatures' boxes.</summary>
    Loot = 13,
    /// <summary>Damage of the lasers on drones of the skill's model.</summary>
    DroneDamage = 14,
    /// <summary>How much faster mining cycles go.</summary>
    MiningSpeed = 15,
    /// <summary>More units from every asteroid, from those of ore, from those of crystal.</summary>
    MiningYield = 16,
    RockYield = 17,
    CrystalYield = 18,
    /// <summary>How much shorter jobs take.</summary>
    ProductionTime = 19,
    /// <summary>More of the material ends up in the refinery's parts (points added to its percentage).</summary>
    RefineYield = 20,
    /// <summary>Jobs more at once (the percent is their number).</summary>
    JobSlots = 21,
    /// <summary>How much shorter researching and copying blueprints takes.</summary>
    ResearchTime = 22,
}
