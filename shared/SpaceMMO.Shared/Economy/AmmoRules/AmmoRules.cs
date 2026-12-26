namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The ammunition a ship carries. It fires only what is in its own hold; at a station the hold is filled up out of what the pilot keeps
/// there, for free (<see cref="Refill"/>).
/// </summary>
public static class AmmoRules
{
    /// <summary>What a ship without a setting of its own takes of the selected laser ammunition, and of the selected rocket if it has a launcher.</summary>
    public const int DefaultRounds = 10_000;
    public const int DefaultRockets = 1_000;
    /// <summary>The laser rounds a pilot comes back with at least after a loss: what the station does not have of them is given.</summary>
    public const int FreeRounds = 1_000;

    /// <summary>How much of each ammunition a ship's hold is filled up to.</summary>
    public static IReadOnlyDictionary<AmmoType, int> TargetsOf(HangarState state, OwnedShip ship)
    {
        if (ship.Refill is { } own) return own;
        var targets = new Dictionary<AmmoType, int> { [state.SelectedAmmo] = DefaultRounds };
        if (state.ItemsOn(ship.Id).Any(item => ItemCatalog.Get(item.Type).IsLauncher)) targets[state.SelectedRocket] = DefaultRockets;
        return targets;
    }

    /// <summary>
    /// Fills the hold of the ship flown up to its targets, as far as this station has the ammunition and the hold the room; nothing out in
    /// space. A ship without a setting of its own that would be left with no laser ammunition the pilot may use takes another kept here, the
    /// weakest first. Returns what was loaded.
    /// </summary>
    public static IReadOnlyDictionary<AmmoType, int> Refill(HangarState state)
    {
        if (state.FindShip(state.ActiveShip) is not { } ship) return new Dictionary<AmmoType, int>();
        var loaded = Load(state, TargetsOf(state, ship));
        if (ship.Refill is not null) return loaded;
        foreach (var type in AmmoCatalog.Lasers.Where(state.CanUse))
        {
            if (AmmoCatalog.Lasers.Any(held => state.Hold.Count(held) > 0 && state.CanUse(held))) break;
            foreach (var (other, rounds) in Load(state, new Dictionary<AmmoType, int> { [type] = DefaultRounds })) loaded[other] = rounds;
        }
        return loaded;
    }

    private static Dictionary<AmmoType, int> Load(HangarState state, IReadOnlyDictionary<AmmoType, int> targets)
    {
        var loaded = new Dictionary<AmmoType, int>();
        if (state.Station == 0 || state.StoreAt(Place.AtStation(state.Station)) is not { Ammo.Count: > 0 } here) return loaded;
        var hold = state.Hold;
        var room = state.RoomAt(Place.InShip(state.ActiveShip));
        foreach (var (type, target) in targets)
        {
            var missing = target - hold.Count(type);
            if (missing > 0 && StorageRules.MoveAmmo(here, hold, type, missing, ref room, out var moved) == HangarError.None) loaded[type] = moved;
        }
        return loaded;
    }

    /// <summary>
    /// Makes sure the pilot can fire after losing a ship: fills the hold up and, while it has fewer than <see cref="FreeRounds"/> of laser
    /// ammunition the pilot may use, takes what is kept here, the weakest first; what is then still missing is given in the plainest.
    /// </summary>
    internal static void LoadToFight(HangarState state)
    {
        int Missing() => FreeRounds - (int)Math.Min(FreeRounds, AmmoCatalog.Lasers.Where(state.CanUse).Sum(type => (long)state.Hold.Count(type)));
        Refill(state);
        foreach (var type in AmmoCatalog.Lasers.Where(state.CanUse))
            if (Missing() > 0) Load(state, new Dictionary<AmmoType, int> { [type] = DefaultRounds });
        if (Missing() is > 0 and var missing) state.Hold.Add(AmmoType.Standard, missing);
    }

    /// <summary>
    /// Sets how much of <paramref name="type"/> a ship is filled up to (0: none of it), and fills it up if it is the one flown.
    /// <paramref name="type"/> 0: back to what is selected (<paramref name="count"/> above 0), or nothing at all (0). A first setting of its own
    /// starts from what the ship took until then.
    /// </summary>
    public static HangarResult SetRefill(HangarState state, AmmoType type, int count, ShipId? ship = null)
    {
        if (state.FindShip(ship ?? state.ActiveShip) is not { } owned) return HangarError.NotOwned;
        if (count is < 0 or > HangarRules.MaxAmmo) return HangarError.InvalidCount;
        if (type == 0) owned.Refill = count > 0 ? null : new Dictionary<AmmoType, int>();
        else if (!AmmoCatalog.IsKnown(type)) return HangarError.UnknownAmmo;
        else
        {
            var targets = TargetsOf(state, owned).ToDictionary(target => target.Key, target => target.Value);
            if (count > 0) targets[type] = count;
            else targets.Remove(type);
            owned.Refill = targets;
        }
        if (owned.Id == state.ActiveShip) Refill(state);
        return HangarError.None;
    }
}
