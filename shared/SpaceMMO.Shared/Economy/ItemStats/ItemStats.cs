namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Values of an item at level 0. A laser adds <see cref="DamageMin"/>-<see cref="DamageMax"/> to every shot, a
/// shield generator adds <see cref="Shield"/> points and takes <see cref="Absorb"/> of each hit on its shield (the dearer
/// the generator, the larger the share; the ship's share is the generators' average weighted by their points,
/// <see cref="LoadoutMath"/>), an engine (speed generator) adds <see cref="Speed"/> m/s.
/// A rocket launcher fires one rocket every <see cref="ReloadMs"/>; a multi rocket launcher loads one rocket every
/// <see cref="ReloadMs"/> and fires all <see cref="Salvo"/> at once when full. Rockets do the damage of their type
/// (<see cref="AmmoCatalog"/>). A mine layer lays a mine at most every <see cref="ReloadMs"/>; an extra is used at most every <see cref="ReloadMs"/>. Each upgrade level raises damage, shield, speed and rocket damage by
/// <see cref="HangarRules.LevelBonus"/>. <see cref="Price"/> is in <see cref="Currency"/>: the special equipment costs
/// Eter.
/// </summary>
public sealed record ItemStats(
    string Name,
    ItemCategory Category,
    long Price,
    int DamageMin = 0,
    int DamageMax = 0,
    int Shield = 0,
    float Speed = 0f,
    int ReloadMs = 0,
    int Salvo = 0,
    Currency Currency = Currency.Credits,
    float Absorb = 0f)
{
    public bool UsesLaserSlot => Category == ItemCategory.Laser;

    public bool IsLauncher => Category is ItemCategory.RocketLauncher or ItemCategory.MultiLauncher;

    public bool IsMineLayer => Category == ItemCategory.MineLayer;
    public bool IsExtra => Category == ItemCategory.Extra;

    /// <summary>The kind of slot the item goes into.</summary>
    public SlotKind Slot => Category switch
    {
        ItemCategory.Laser => SlotKind.Laser,
        ItemCategory.RocketLauncher => SlotKind.RocketLauncher,
        ItemCategory.MultiLauncher => SlotKind.MultiLauncher,
        ItemCategory.MineLayer => SlotKind.MineLayer,
        ItemCategory.Extra => SlotKind.Extra,
        _ => SlotKind.Generator,
    };
}
