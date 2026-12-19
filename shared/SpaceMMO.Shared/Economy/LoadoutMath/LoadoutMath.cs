using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A player ship's values with its equipment and its drones' (the active configuration): laser damage is the sum of
/// the lasers, shield the sum of the shield generators (and the share of each hit the shield takes, their
/// <see cref="ItemStats.Absorb"/> weighted by their points), and engines add speed. Upgrade levels raise each item's
/// values, and a drone's level raises what it carries. While Aegit or Velox strengthens the generators
/// (<see cref="HangarState.BoostEndsMs"/>), the shield or speed they give grows by <see cref="MaterialCatalog.BoostFactor"/>.
/// </summary>
public static class LoadoutMath
{
    /// <summary>Values of the active ship in <paramref name="state"/>, with the active configuration (drones included).</summary>
    public static ShipStats Compute(HangarState state) => Compute(state.ActiveShip, state.ActiveItems, state);

    /// <param name="state">The hangar the items are from: for the levels of the drones carrying some, and the
    /// generator boosts. Without it, items count at their own level only.</param>
    /// <param name="config">The configuration the items are in (default: the active one).</param>
    public static ShipStats Compute(ShipType ship, IEnumerable<OwnedItem> equipped, HangarState? state = null,
        int? config = null)
    {
        var stats = ShipCatalog.Get(ship);
        if (state?.ShipLevel(ship) is > 0 and var shipLevel)
            stats = stats with
            {
                MaxHull = Scale(stats.MaxHull, 1f + HangarRules.ShipHullBonus * shipLevel),
                Speed = stats.Speed * (1f + HangarRules.ShipSpeedBonus * shipLevel),
            };
        int damageMin = 0, damageMax = 0, shield = 0;
        var speed = 0f;
        var absorbWeighted = 0f;
        foreach (var item in equipped)
        {
            var itemStats = ItemCatalog.Get(item.Type);
            var factor = LevelFactor(item.Level) * DroneFactor(state, item, config);
            damageMin += Scale(itemStats.DamageMin, factor);
            damageMax += Scale(itemStats.DamageMax, factor);
            var points = Scale(itemStats.Shield, factor);
            shield += points;
            absorbWeighted += points * itemStats.Absorb;
            speed += itemStats.Speed * factor;
        }
        var absorb = shield > 0 ? absorbWeighted / shield : stats.ShieldAbsorb;
        if (state?.IsBoosted(MaterialType.Aegit) == true) shield = Scale(shield, MaterialCatalog.BoostFactor);
        if (state?.IsBoosted(MaterialType.Velox) == true) speed *= MaterialCatalog.BoostFactor;
        return stats with
        {
            LaserDamageMin = stats.LaserDamageMin + damageMin,
            LaserDamageMax = stats.LaserDamageMax + damageMax,
            MaxShield = stats.MaxShield + shield,
            Speed = stats.Speed + speed,
            ShieldAbsorb = absorb,
        };
    }

    /// <summary>How much the drone carrying <paramref name="item"/> in <paramref name="config"/> (default: the active one) strengthens it (1 if none).</summary>
    public static float DroneFactor(HangarState? state, OwnedItem item, int? config = null) =>
        state is not null && item.DroneIn(state.ActiveShip, config ?? state.ActiveConfig) is { } droneId
                          && state.FindDrone(droneId) is { } drone
            ? LevelFactor(drone.Level)
            : 1f;

    /// <summary>Lasers in use (active configuration, drones included): each shot uses one round of ammunition per laser.</summary>
    public static int LaserCount(HangarState state) =>
        state.ActiveItems.Count(item => ItemCatalog.Get(item.Type).UsesLaserSlot);

    /// <summary>The rocket launchers and multi rocket launchers in use (active configuration of the active ship).</summary>
    public static IEnumerable<OwnedItem> Launchers(HangarState state) =>
        state.ItemsIn(state.ActiveShip, state.ActiveConfig).Where(item => ItemCatalog.Get(item.Type).IsLauncher);

    /// <summary>The mine layer in use (active configuration of the active ship), if any.</summary>
    public static OwnedItem? MineLayer(HangarState state) =>
        state.ItemsIn(state.ActiveShip, state.ActiveConfig).FirstOrDefault(item => ItemCatalog.Get(item.Type).IsMineLayer);

    /// <summary>The extras in use (active configuration of the active ship).</summary>
    public static IEnumerable<OwnedItem> Extras(HangarState state) =>
        state.ItemsIn(state.ActiveShip, state.ActiveConfig).Where(item => ItemCatalog.Get(item.Type).IsExtra);

    /// <summary>An extra of <paramref name="type"/> in use, if one is fitted.</summary>
    public static OwnedItem? Extra(HangarState state, ItemType type) => Extras(state).FirstOrDefault(item => item.Type == type);

    public static float LevelFactor(int level) => 1f + HangarRules.LevelBonus * level;

    private static int Scale(int value, float factor) => (int)MathF.Round(value * factor);
}
