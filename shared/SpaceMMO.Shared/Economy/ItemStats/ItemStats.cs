namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Values of an item model. A laser adds <see cref="DamageMin"/>-<see cref="DamageMax"/> to every shot.
/// The rocket launchers of a ship load together, as long as the slowest one's <see cref="ReloadMs"/>, and fire
/// together, one rocket each. Rockets do the damage of their type (<see cref="AmmoCatalog"/>). The pilot's
/// mastery of the model raises its damage (<see cref="Progression.Mastery"/>), a mining tool's <see cref="Yield"/>:
/// the units it breaks off in a cycle (<see cref="MiningMath"/>). On a ship it needs <see cref="Power"/> and <see cref="Cpu"/>
/// of the ship's (<see cref="Fitting"/>). <see cref="Price"/> is in <see cref="Currency"/>: the special equipment costs
/// Eter. Not fitted, it takes <see cref="Volume"/> units of a hold.
/// </summary>
public sealed record ItemStats(
    string Name,
    ItemCategory Category,
    long Price,
    int Power,
    int Cpu,
    int DamageMin = 0,
    int DamageMax = 0,
    int ReloadMs = 0,
    Currency Currency = Currency.Credits,
    int Yield = 0,
    int Volume = 0)
{
    public bool IsLaser => Category == ItemCategory.Laser;

    public bool IsLauncher => Category == ItemCategory.RocketLauncher;

    public bool IsMiningTool => Category is ItemCategory.MiningLaser or ItemCategory.CrystalCutter;

    /// <summary>The kind of slot the item goes into.</summary>
    public SlotKind Slot => SlotKind.Weapon;
}
