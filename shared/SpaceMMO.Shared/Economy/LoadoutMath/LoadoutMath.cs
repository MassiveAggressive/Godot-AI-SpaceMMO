using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A player ship's values with its equipment and its drones' (the active configuration): laser damage is the sum of
/// the lasers, shield the sum of the shield generators, and engines add speed. Upgrade levels raise each item's
/// values.
/// </summary>
public static class LoadoutMath
{
    /// <summary>Values of the active ship in <paramref name="state"/>, with the active configuration (drones included).</summary>
    public static ShipStats Compute(HangarState state) => Compute(state.ActiveShip, state.ActiveItems);

    public static ShipStats Compute(ShipType ship, IEnumerable<OwnedItem> equipped)
    {
        var stats = ShipCatalog.Get(ship);
        int damageMin = 0, damageMax = 0, shield = 0;
        var speed = 0f;
        foreach (var item in equipped)
        {
            var itemStats = ItemCatalog.Get(item.Type);
            var factor = LevelFactor(item.Level);
            damageMin += Scale(itemStats.DamageMin, factor);
            damageMax += Scale(itemStats.DamageMax, factor);
            shield += Scale(itemStats.Shield, factor);
            speed += itemStats.Speed * factor;
        }
        return stats with
        {
            LaserDamageMin = stats.LaserDamageMin + damageMin,
            LaserDamageMax = stats.LaserDamageMax + damageMax,
            MaxShield = stats.MaxShield + shield,
            Speed = stats.Speed + speed,
        };
    }

    /// <summary>Lasers in use (active configuration, drones included): each shot uses one round of ammunition per laser.</summary>
    public static int LaserCount(HangarState state) =>
        state.ActiveItems.Count(item => ItemCatalog.Get(item.Type).UsesLaserSlot);

    /// <summary>The rocket launchers and multi rocket launchers in use (active configuration of the active ship).</summary>
    public static IEnumerable<OwnedItem> Launchers(HangarState state) =>
        state.ItemsIn(state.ActiveShip, state.ActiveConfig).Where(item => ItemCatalog.Get(item.Type).IsLauncher);

    public static float LevelFactor(int level) => 1f + HangarRules.LevelBonus * level;

    private static int Scale(int value, float factor) => (int)MathF.Round(value * factor);
}
