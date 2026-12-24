using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The power grid and CPU of a ship: every item fitted to the ship itself needs some of both
/// (<see cref="ItemStats.Power"/>, <see cref="ItemStats.Cpu"/>). Items come online in the order they were fitted
/// (<see cref="ItemFit.Order"/>), each while what is left of the ship's power and CPU (<see cref="ShipStats.Power"/>,
/// <see cref="ShipStats.Cpu"/>) still feeds it; the rest stay offline and do nothing. Fitting more than the ship can feed
/// is allowed: taking an online item off brings offline ones online. Items the pilot's skills do not allow
/// (<see cref="HangarState.CanUse(ItemType)"/>) do not work anyway and take nothing. What drones and the pet carry runs on
/// their own power, not the ship's.
/// </summary>
public static class Fitting
{
    /// <summary>The items fitted to <paramref name="ship"/> itself, in the order they were fitted.</summary>
    public static List<OwnedItem> Fitted(HangarState state, ShipId ship) =>
        state.ItemsOn(ship).OrderBy(item => item.FitOn(ship)!.Order).ThenBy(item => item.Id).ToList();

    /// <summary>What <paramref name="ship"/> has and uses of its power and CPU, and which of its items are online.</summary>
    public static FittingState Of(HangarState state, ShipId ship)
    {
        var type = state.TypeOf(ship);
        var stats = ShipCatalog.IsPlayerShip(type) ? ShipCatalog.Get(type) : null;
        return Of(stats?.Power ?? 0, stats?.Cpu ?? 0, Fitted(state, ship).Where(item => state.CanUse(item.Type)));
    }

    /// <summary>The same for <paramref name="items"/>, in this order, on a ship with this much power and CPU.</summary>
    public static FittingState Of(int power, int cpu, IEnumerable<OwnedItem> items)
    {
        int powerUsed = 0, cpuUsed = 0, powerFitted = 0, cpuFitted = 0;
        var online = new HashSet<int>();
        foreach (var item in items)
        {
            var needs = ItemCatalog.Get(item.Type);
            powerFitted += needs.Power;
            cpuFitted += needs.Cpu;
            if (powerUsed + needs.Power > power || cpuUsed + needs.Cpu > cpu) continue;
            powerUsed += needs.Power;
            cpuUsed += needs.Cpu;
            online.Add(item.Id);
        }
        return new FittingState(power, cpu, powerUsed, cpuUsed, powerFitted, cpuFitted, online);
    }

    /// <summary>
    /// The lasers for a ship that must not start with an empty or a dark slot (<see cref="HangarState.GiveStarterShip"/>):
    /// of <paramref name="lasers"/> the strongest first, but only those that leave enough power and CPU for a
    /// <paramref name="filler"/> in each of the other <paramref name="count"/> slots.
    /// </summary>
    public static List<OwnedItem> PickFor(ShipType ship, IEnumerable<OwnedItem> lasers, int count, ItemType filler)
    {
        var stats = ShipCatalog.Get(ship);
        var least = ItemCatalog.Get(filler);
        int power = stats.Power, cpu = stats.Cpu;
        var picked = new List<OwnedItem>();
        foreach (var laser in lasers.OrderByDescending(item => ItemCatalog.Get(item.Type).DamageMax))
        {
            var others = count - picked.Count - 1;
            if (others < 0) break;
            var needs = ItemCatalog.Get(laser.Type);
            if (needs.Power > power - others * least.Power || needs.Cpu > cpu - others * least.Cpu) continue;
            power -= needs.Power;
            cpu -= needs.Cpu;
            picked.Add(laser);
        }
        return picked;
    }
}
