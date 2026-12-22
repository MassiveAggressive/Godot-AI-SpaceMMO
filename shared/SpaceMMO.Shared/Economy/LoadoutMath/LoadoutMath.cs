using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A player ship's values with its equipment and its drones' (the active ship's layout): hull, shield and speed are the
/// ship's own (<see cref="ShipCatalog"/>, raised by its upgrade level), laser damage is the sum of the lasers the pilot's
/// skills allow (<see cref="HangarState.WorkingItems"/>). Upgrade
/// levels raise each item's values, and a drone's level raises what it carries. While Aegit or Velox is put in
/// (<see cref="HangarState.BoostEndsMs"/>), the shield or the speed grows by <see cref="MaterialCatalog.BoostFactor"/>.
/// </summary>
public static class LoadoutMath
{
    /// <summary>Values of the active ship in <paramref name="state"/>, with its layout (drones included).</summary>
    public static ShipStats Compute(HangarState state) => Compute(state.ActiveShip, state.ActiveItems, state);

    /// <param name="state">The hangar the items are from: for the levels of the drones carrying some, and the
    /// shield and speed boosts. Without it, items count at their own level only.</param>
    public static ShipStats Compute(ShipType ship, IEnumerable<OwnedItem> equipped, HangarState? state = null)
    {
        var stats = ShipCatalog.Get(ship);
        if (state?.ShipLevel(ship) is > 0 and var shipLevel)
            stats = stats with
            {
                MaxHull = Scale(stats.MaxHull, 1f + HangarRules.ShipHullBonus * shipLevel),
                MaxShield = Scale(stats.MaxShield, 1f + HangarRules.ShipHullBonus * shipLevel),
                Speed = stats.Speed * (1f + HangarRules.ShipSpeedBonus * shipLevel),
            };
        int damageMin = 0, damageMax = 0;
        foreach (var item in equipped)
        {
            var itemStats = ItemCatalog.Get(item.Type);
            var factor = LevelFactor(item.Level) * DroneFactor(state, item);
            damageMin += Scale(itemStats.DamageMin, factor);
            damageMax += Scale(itemStats.DamageMax, factor);
        }
        var shield = stats.MaxShield;
        var speed = stats.Speed;
        if (state?.IsBoosted(MaterialType.Aegit) == true) shield = Scale(shield, MaterialCatalog.BoostFactor);
        if (state?.IsBoosted(MaterialType.Velox) == true) speed *= MaterialCatalog.BoostFactor;
        return stats with
        {
            LaserDamageMin = stats.LaserDamageMin + damageMin,
            LaserDamageMax = stats.LaserDamageMax + damageMax,
            MaxShield = shield,
            Speed = speed,
        };
    }

    /// <summary>How much the drone carrying <paramref name="item"/> on the active ship strengthens it (1 if none).</summary>
    public static float DroneFactor(HangarState? state, OwnedItem item) =>
        state is not null && item.DroneIn(state.ActiveShip) is { } droneId
                          && state.FindDrone(droneId) is { } drone
            ? LevelFactor(drone.Level)
            : 1f;

    /// <summary>Lasers in use (the active ship and its drones): each shot uses one round of ammunition per laser.</summary>
    public static int LaserCount(HangarState state) =>
        state.ActiveItems.Count(item => ItemCatalog.Get(item.Type).IsLaser);

    /// <summary>The rocket launchers in use (on the active ship).</summary>
    public static IEnumerable<OwnedItem> Launchers(HangarState state) =>
        state.ItemsOn(state.ActiveShip).Where(item => ItemCatalog.Get(item.Type).IsLauncher && state.CanUse(item.Type));

    /// <summary>The share of the laser damage of the active ship that each kind of its drones does (empty without any).</summary>
    public static IReadOnlyDictionary<DroneType, float> DroneShares(HangarState state)
    {
        var shares = new Dictionary<DroneType, float>();
        if (state.Drones.Count == 0) return shares;
        var total = 0f;
        foreach (var item in state.ActiveItems)
        {
            var stats = ItemCatalog.Get(item.Type);
            var damage = (stats.DamageMin + stats.DamageMax) * LevelFactor(item.Level) * DroneFactor(state, item);
            total += damage;
            if (item.DroneIn(state.ActiveShip) is { } id && state.FindDrone(id) is { } drone && damage > 0)
                shares[drone.Type] = shares.GetValueOrDefault(drone.Type) + damage;
        }
        foreach (var type in shares.Keys.ToList()) shares[type] /= total;
        return shares;
    }

    /// <summary>How long the launchers of a ship take to load, together: as long as the slowest of them (0 without any).</summary>
    public static int LauncherReloadMs(IEnumerable<OwnedItem> launchers) =>
        launchers.Select(item => ItemCatalog.Get(item.Type).ReloadMs).DefaultIfEmpty(0).Max();

    public static float LevelFactor(int level) => 1f + HangarRules.LevelBonus * level;

    private static int Scale(int value, float factor) => (int)MathF.Round(value * factor);
}
