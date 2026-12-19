namespace SpaceMMO.Shared.Progression;

/// <summary>A skill (<see cref="SkillCatalog"/>). Stored by name in saved hangars: never rename.</summary>
public enum SkillType : byte
{
    LaserAccuracy = 1,
    RocketAccuracy = 2,
    CrystalYield = 3,
    LootYield = 4,
    ItemEngineering = 5,
    ShipEngineering = 6,
}
