using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A player ship's values with its equipment and its drones' (the active ship's layout): hull, shield and speed are the
/// ship's own (<see cref="ShipCatalog"/>), laser damage is the sum of the lasers the pilot's
/// skills allow (<see cref="HangarState.WorkingItems"/>), each as strong as the pilot's mastery of its model makes it
/// (<see cref="Mastery"/>). While Aegit or Velox is put in
/// (<see cref="HangarState.BoostEndsMs"/>), the shield or the speed grows by <see cref="MaterialCatalog.BoostFactor"/>.
/// </summary>
public static class LoadoutMath
{
    /// <summary>Values of the active ship in <paramref name="state"/>, with its layout (drones included).</summary>
    public static ShipStats Compute(HangarState state) => Compute(state.ActiveShip, state.ActiveItems, state);

    /// <param name="state">The hangar the items are from: for the pilot's mastery and the shield and speed
    /// boosts. Without it, items count as they come.</param>
    public static ShipStats Compute(ShipType ship, IEnumerable<OwnedItem> equipped, HangarState? state = null)
    {
        var stats = ShipCatalog.Get(ship);
        int damageMin = 0, damageMax = 0;
        foreach (var item in equipped)
        {
            var itemStats = ItemCatalog.Get(item.Type);
            var factor = state is null ? 1f : Mastery.Factor(state.Skills, item.Type);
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

    /// <summary>Lasers in use (the active ship and its drones): each shot uses one round of ammunition per laser.</summary>
    public static int LaserCount(HangarState state) =>
        state.ActiveItems.Count(item => ItemCatalog.Get(item.Type).IsLaser);

    /// <summary>The rocket launchers in use (on the active ship).</summary>
    public static IEnumerable<OwnedItem> Launchers(HangarState state) =>
        state.ItemsOn(state.ActiveShip).Where(item => ItemCatalog.Get(item.Type).IsLauncher && state.CanUse(item.Type));

    /// <summary>The share of the laser damage of the active ship that each kind of its drones does (empty without any).</summary>
    public static IReadOnlyDictionary<DroneType, float> DroneShares(HangarState state)
    {
        if (state.Drones.Count == 0) return new Dictionary<DroneType, float>();
        return Shares(state, state.ActiveItems,
            item => item.DroneIn(state.ActiveShip) is { } id ? state.FindDrone(id)?.Type : null);
    }

    /// <summary>The share of their laser damage that each model among <paramref name="items"/> does.</summary>
    public static IReadOnlyDictionary<ItemType, float> ModelShares(HangarState state, IEnumerable<OwnedItem> items) =>
        Shares<ItemType>(state, items, item => item.Type);

    /// <summary>The lasers that work on the pet (on the active ship's layout).</summary>
    public static IEnumerable<OwnedItem> PetItems(HangarState state) =>
        state.ItemsOnPet(state.ActiveShip).Where(item => state.CanUse(item.Type));

    private static Dictionary<T, float> Shares<T>(HangarState state, IEnumerable<OwnedItem> items, Func<OwnedItem, T?> groupOf)
        where T : struct
    {
        var shares = new Dictionary<T, float>();
        var total = 0f;
        foreach (var item in items)
        {
            var stats = ItemCatalog.Get(item.Type);
            var damage = (stats.DamageMin + stats.DamageMax) * Mastery.Factor(state.Skills, item.Type);
            if (damage <= 0) continue;
            total += damage;
            if (groupOf(item) is { } group) shares[group] = shares.GetValueOrDefault(group) + damage;
        }
        foreach (var group in shares.Keys.ToList()) shares[group] /= total;
        return shares;
    }

    /// <summary>How long the launchers of a ship take to load, together: as long as the slowest of them (0 without any).</summary>
    public static int LauncherReloadMs(IEnumerable<OwnedItem> launchers) =>
        launchers.Select(item => ItemCatalog.Get(item.Type).ReloadMs).DefaultIfEmpty(0).Max();

    private static int Scale(int value, float factor) => (int)MathF.Round(value * factor);
}
