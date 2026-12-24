using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A player ship's values with its equipment and its drones' (the active ship's layout): hull, shield and speed are the
/// ship's own (<see cref="ShipCatalog"/>), laser damage is the sum of the lasers the pilot's
/// skills allow and the ship's power and CPU feed (<see cref="HangarState.WorkingItems"/>), each as strong as the pilot's mastery of its model makes it
/// (<see cref="Mastery"/>). The skills' bonuses (<see cref="SkillBonuses"/>) come on top of it all. While Aegit or Velox is put in
/// (<see cref="HangarState.BoostEndsMs"/>), the shield or the speed grows by <see cref="MaterialCatalog.BoostFactor"/>.
/// </summary>
public static class LoadoutMath
{
    /// <summary>Values of the active ship in <paramref name="state"/>, with its layout (drones included).</summary>
    public static ShipStats Compute(HangarState state) => Compute(state, state.ActiveShip);

    /// <summary>Values one of the pilot's ships would fly with, with its layout (drones included).</summary>
    public static ShipStats Compute(HangarState state, ShipId ship) =>
        Compute(state.TypeOf(ship), state.WorkingItems(ship), state, ship);

    /// <param name="state">The hangar the items are from: for the pilot's mastery, skills and the shield and speed
    /// boosts. Without it, items count as they come.</param>
    /// <param name="id">Which of the pilot's ships it is, to know the drones the items are on (null: none are).</param>
    public static ShipStats Compute(ShipType ship, IEnumerable<OwnedItem> equipped, HangarState? state = null, ShipId? id = null)
    {
        var stats = ShipCatalog.Get(ship);
        float damageMin = 0, damageMax = 0;
        foreach (var item in equipped)
        {
            var itemStats = ItemCatalog.Get(item.Type);
            var factor = state is null ? 1f : LaserFactor(state, item, id);
            damageMin += itemStats.DamageMin * factor;
            damageMax += itemStats.DamageMax * factor;
        }
        float Bonus(BonusKind kind) => state is null ? 0f : SkillBonuses.Total(state.Skills, kind, ship);
        var laser = 1f + Bonus(BonusKind.LaserDamage);
        var shield = stats.MaxShield * (1f + Bonus(BonusKind.Shield));
        var speed = stats.Speed * (1f + Bonus(BonusKind.Speed));
        if (state?.IsBoosted(MaterialType.Aegit) == true) shield *= MaterialCatalog.BoostFactor;
        if (state?.IsBoosted(MaterialType.Velox) == true) speed *= MaterialCatalog.BoostFactor;
        return stats with
        {
            LaserDamageMin = stats.LaserDamageMin + Round(damageMin * laser),
            LaserDamageMax = stats.LaserDamageMax + Round(damageMax * laser),
            LaserRange = stats.LaserRange * (1f + Bonus(BonusKind.LaserRange)),
            HitChance = SkillBonuses.HitChance(stats.HitChance, Bonus(BonusKind.LaserMisses)),
            MaxHull = Round(stats.MaxHull * (1f + Bonus(BonusKind.Hull))),
            MaxShield = Round(shield),
            Speed = speed,
        };
    }

    /// <summary>How much stronger a laser is than its plain model: the model's mastery, and the skill of the drone model it is on.</summary>
    private static float LaserFactor(HangarState state, OwnedItem item, ShipId? ship)
    {
        var factor = Mastery.Factor(state.Skills, item.Type);
        if (ship is { } on && item.DroneIn(on) is { } id && state.FindDrone(id) is { } drone) factor *= 1f + SkillBonuses.OnDrone(state.Skills, drone.Type);
        return factor;
    }

    /// <summary>A rocket's damage from a launcher of <paramref name="launcher"/> on the active ship.</summary>
    public static float RocketDamage(HangarState state, AmmoType rocket, ItemType launcher) =>
        AmmoCatalog.Get(rocket).Damage * Mastery.Factor(state.Skills, launcher)
        * (1f + SkillBonuses.Total(state.Skills, BonusKind.RocketDamage, state.ActiveType));

    /// <summary>Lasers in use (the active ship and its drones): each shot uses one round of ammunition per laser.</summary>
    public static int LaserCount(HangarState state) =>
        state.ActiveItems.Count(item => ItemCatalog.Get(item.Type).IsLaser);

    /// <summary>The lasers that work on the active ship itself (not on its drones).</summary>
    public static IEnumerable<OwnedItem> ShipLasers(HangarState state) =>
        state.ActiveItems.Where(item => item.IsIn(state.ActiveShip) && ItemCatalog.Get(item.Type).IsLaser);

    /// <summary>The lasers that work on the active ship's drones, which fire together.</summary>
    public static IEnumerable<OwnedItem> DroneLasers(HangarState state) =>
        state.ActiveItems.Where(item => !item.IsIn(state.ActiveShip) && ItemCatalog.Get(item.Type).IsLaser);

    /// <summary>The rocket launchers in use (on the active ship).</summary>
    public static IEnumerable<OwnedItem> Launchers(HangarState state) =>
        state.ActiveItems.Where(item => item.IsIn(state.ActiveShip) && ItemCatalog.Get(item.Type).IsLauncher);

    /// <summary>The share of the damage of these lasers (all of the active ship's) that each kind of its drones does (empty without any).</summary>
    public static IReadOnlyDictionary<DroneType, float> DroneShares(HangarState state, IEnumerable<OwnedItem>? lasers = null)
    {
        if (state.Drones.Count == 0) return new Dictionary<DroneType, float>();
        return Shares(state, lasers ?? state.ActiveItems,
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
            var damage = (stats.DamageMin + stats.DamageMax) * LaserFactor(state, item, state.ActiveShip);
            if (damage <= 0) continue;
            total += damage;
            if (groupOf(item) is { } group) shares[group] = shares.GetValueOrDefault(group) + damage;
        }
        foreach (var group in shares.Keys.ToList()) shares[group] /= total;
        return shares;
    }

    /// <summary>
    /// How long the active ship's launchers take to load, together: as long as the slowest of them (0 without any), less
    /// with the pilot's skill.
    /// </summary>
    public static int LauncherReloadMs(HangarState state) =>
        Round(Launchers(state).Select(item => ItemCatalog.Get(item.Type).ReloadMs).DefaultIfEmpty(0).Max()
              / (1f + SkillBonuses.Total(state.Skills, BonusKind.LoadSpeed, state.ActiveType)));

    private static int Round(float value) => (int)MathF.Round(value);
}
