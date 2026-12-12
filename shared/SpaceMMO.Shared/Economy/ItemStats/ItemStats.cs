namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Values of an item at level 0. A laser adds <see cref="DamageMin"/>-<see cref="DamageMax"/> to every shot, a
/// shield generator adds <see cref="Shield"/> points, an engine adds <see cref="Speed"/> m/s. Each upgrade level
/// raises these by <see cref="HangarRules.LevelBonus"/>.
/// </summary>
public sealed record ItemStats(
    string Name,
    ItemCategory Category,
    long Price,
    int DamageMin = 0,
    int DamageMax = 0,
    int Shield = 0,
    float Speed = 0f)
{
    public bool UsesLaserSlot => Category == ItemCategory.Laser;
}
