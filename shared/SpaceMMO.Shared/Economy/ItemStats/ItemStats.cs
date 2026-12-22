namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Values of an item at level 0. A laser adds <see cref="DamageMin"/>-<see cref="DamageMax"/> to every shot.
/// The rocket launchers of a ship load together, as long as the slowest one's <see cref="ReloadMs"/>, and fire
/// together, one rocket each. Rockets do the damage of their type (<see cref="AmmoCatalog"/>). Each upgrade level raises
/// damage and rocket damage by <see cref="HangarRules.LevelBonus"/>. <see cref="Price"/> is in <see cref="Currency"/>: the special equipment costs
/// Eter.
/// </summary>
public sealed record ItemStats(
    string Name,
    ItemCategory Category,
    long Price,
    int DamageMin = 0,
    int DamageMax = 0,
    int ReloadMs = 0,
    Currency Currency = Currency.Credits)
{
    public bool IsLaser => Category == ItemCategory.Laser;

    public bool IsLauncher => Category == ItemCategory.RocketLauncher;

    /// <summary>The kind of slot the item goes into.</summary>
    public SlotKind Slot => SlotKind.Weapon;
}
