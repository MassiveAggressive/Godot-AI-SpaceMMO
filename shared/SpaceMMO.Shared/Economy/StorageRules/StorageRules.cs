using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Moving things between the places a pilot can reach (<see cref="HangarState.IsHere(Place)"/>): this station's inventory, the holds of the
/// ship flown and of those parked here, and their pets' holds. What finds no room stays where it was. That the pet of the ship flown
/// is close enough while it is out, and that things come off a ship only at a base, is the server's check.
/// </summary>
public static class StorageRules
{
    /// <summary>
    /// Moves the things named by <paramref name="ids"/> (items, drones, pets and blueprints, wherever within reach they are; from a ship they come
    /// off first) and the <paramref name="goods"/> in <paramref name="from"/> to <paramref name="to"/>, as far as there is room.
    /// </summary>
    public static HangarResult Move(HangarState state, IReadOnlyCollection<int> ids, IReadOnlyCollection<Goods> goods, Place from, Place to)
    {
        if (!state.IsHere(to)) return HangarError.NotHere;
        if (goods.Count > 0 && !state.IsHere(from)) return HangarError.NotHere;
        var room = state.RoomAt(to);
        var error = HangarError.NotOwned;
        var (moved, loadout) = (false, false);
        foreach (var id in ids.Distinct())
        {
            var result = MoveThing(state, id, to, ref room);
            moved |= result.Ok;
            loadout |= result.LoadoutChanged;
            if (!result.Ok) error = result.Error;
        }
        if (from != to)
            foreach (var one in goods)
            {
                var result = MoveGoods(state, one, from, to, ref room);
                moved |= result == HangarError.None;
                if (result != HangarError.None) error = result;
            }
        return moved ? new HangarResult(HangarError.None, LoadoutChanged: loadout) : error;
    }

    /// <summary>Whether moving something of these to a place would do anything (for the client to show where a drag can end).</summary>
    public static bool CanMove(HangarState state, IReadOnlyCollection<int> ids, IReadOnlyCollection<Goods> goods, Place from, Place to)
    {
        if (!state.IsHere(to) || state.RoomAt(to) <= 0) return false;
        if (goods.Count > 0 && from != to && state.IsHere(from)
            && (to.Kind != PlaceKind.Pet || goods.Any(one => one.Kind == GoodsKind.Material))) return true;
        return to.Kind != PlaceKind.Pet && ids.Any(id => PlaceOf(state, id) is { } at && at != to);
    }

    /// <summary>Where a thing is kept (the default place while it is on a ship); null if the pilot has no such thing.</summary>
    public static Place? PlaceOf(HangarState state, int id) =>
        state.FindItem(id)?.At ?? state.FindDrone(id)?.At ?? state.FindPet(id)?.At ?? state.FindBlueprint(id)?.At;

    /// <summary>Whether a thing is on a ship: an item fitted, a drone or a pet put with one.</summary>
    public static bool IsOnShip(HangarState state, int id) => ShipOf(state, id) is not null;

    private static ShipId? ShipOf(HangarState state, int id) => state.FindItem(id)?.Fit?.Ship
        ?? (state.FindDrone(id) is { } drone ? state.ShipWith(drone)?.Id : null)
        ?? (state.FindPet(id) is { } pet ? state.ShipWith(pet)?.Id : null);

    private static HangarResult MoveThing(HangarState state, int id, Place to, ref long room)
    {
        if (PlaceOf(state, id) is not { } at) return HangarError.NotOwned;
        if (at == to) return HangarError.AlreadyThere;
        if (to.Kind == PlaceKind.Pet) return HangarError.OnlyMaterials;
        if (state.FindBlueprint(id) is { } blueprint) return MoveBlueprint(state, blueprint, to, ref room);
        var (item, drone, pet) = (state.FindItem(id), state.FindDrone(id), state.FindPet(id));
        if (!(item is not null ? state.IsHere(item) : drone is not null ? state.IsHere(drone) : state.IsHere(pet!))) return HangarError.NotHere;
        long volume = item is not null ? ItemCatalog.Get(item.Type).Volume
            : drone is not null ? DroneCatalog.Get(drone.Type).Volume
            : HangarState.VolumeOf(pet!);
        if (volume > room) return HangarError.HoldFull;
        var changed = false;
        if (ShipOf(state, id) is { } on)
        {
            var off = LoadoutRules.TakeOff(state, [id], on);
            if (!off.Ok) return off;
            changed = off.LoadoutChanged;
        }
        if (item is not null) item.At = to;
        else if (drone is not null) drone.At = to;
        else pet!.At = to;
        room -= volume;
        return new HangarResult(HangarError.None, LoadoutChanged: changed);
    }

    /// <summary>A blueprint stays at its station while a job there runs with it.</summary>
    private static HangarResult MoveBlueprint(HangarState state, OwnedBlueprint blueprint, Place to, ref long room)
    {
        if (!state.IsHere(blueprint.At)) return HangarError.NotHere;
        if (state.IsInUse(blueprint)) return HangarError.BlueprintInUse;
        if (OwnedBlueprint.Volume > room) return HangarError.HoldFull;
        blueprint.At = to;
        room -= OwnedBlueprint.Volume;
        return HangarError.None;
    }

    private static HangarError MoveGoods(HangarState state, Goods goods, Place from, Place to, ref long room)
    {
        if (goods.Count < 0) return HangarError.InvalidCount;
        switch (goods.Kind)
        {
            case GoodsKind.Material when MaterialCatalog.IsKnown((MaterialType)goods.Type):
                return MoveGoods(state.MaterialsAt(from), state.MaterialsAt(to), (MaterialType)goods.Type, goods.Count, 1, ref room);
            case GoodsKind.PetModule when PetCatalog.IsKnown((PetModule)goods.Type):
                return MoveGoods(state.StoreAt(from)?.PetModules, state.StoreAt(to)?.PetModules, (PetModule)goods.Type, goods.Count,
                    PetCatalog.ModuleVolume, ref room);
            case GoodsKind.Part when RefineCatalog.IsKnown((PartType)goods.Type):
                return MoveGoods(state.StoreAt(from)?.Parts, state.StoreAt(to)?.Parts, (PartType)goods.Type, goods.Count, 1, ref room);
            case GoodsKind.Ammo when AmmoCatalog.IsKnown((AmmoType)goods.Type):
                return state.StoreAt(from) is not { } source ? HangarError.NotOwned
                    : state.StoreAt(to) is not { } target ? HangarError.OnlyMaterials
                    : MoveAmmo(source, target, (AmmoType)goods.Type, goods.Count, ref room, out _);
            default:
                return HangarError.UnknownItem;
        }
    }

    private static HangarError MoveGoods<T>(Dictionary<T, int>? from, Dictionary<T, int>? to, T type, int count, int volume, ref long room)
        where T : notnull
    {
        if (to is null) return HangarError.OnlyMaterials;
        if (from?.GetValueOrDefault(type) is not (> 0 and var held)) return HangarError.NotOwned;
        long units = count == 0 ? held : Math.Min(count, held);
        units = Math.Min(units, Math.Min(room / volume, int.MaxValue - to.GetValueOrDefault(type)));
        if (units <= 0) return HangarError.HoldFull;
        Store.Take(from, type, (int)units);
        Store.Add(to, type, units);
        room -= units * volume;
        return HangarError.None;
    }

    /// <summary>
    /// Moves up to <paramref name="count"/> rounds (0: all) of an ammunition; many of them share one unit of <paramref name="room"/>, so
    /// those that fill up a unit already taken there cost none.
    /// </summary>
    internal static HangarError MoveAmmo(Store from, Store to, AmmoType type, int count, ref long room, out int moved)
    {
        moved = 0;
        var (held, there) = (from.Count(type), to.Count(type));
        if (held <= 0) return HangarError.NotOwned;
        var taken = Store.VolumeOf(type, there);
        var most = room >= int.MaxValue ? int.MaxValue : (taken + Math.Max(0, room)) * AmmoCatalog.Get(type).PerUnit;
        moved = (int)Math.Min(count == 0 ? held : Math.Min(count, held), Math.Max(0, Math.Min(most, int.MaxValue) - there));
        if (moved <= 0) return HangarError.HoldFull;
        Store.Take(from.Ammo, type, moved);
        to.Add(type, moved);
        room -= Store.VolumeOf(type, there + (long)moved) - taken;
        return HangarError.None;
    }

    /// <summary>Brings the pilot's things from every other station, and the ships parked there, to this one (testing).</summary>
    public static void BringAll(HangarState state)
    {
        var here = Place.AtStation(state.Station);
        foreach (var map in state.Stations.Keys.Where(map => map != here.Id).ToList())
            if (state.Stations.Remove(map, out var goods)) state.StoreAt(here)!.AddAll(goods);
        foreach (var ship in state.Ships.Where(ship => ship.Station != 0)) ship.Station = here.Id;
        foreach (var item in state.Items.Where(item => item.At.Kind == PlaceKind.Station)) item.At = here;
        foreach (var drone in state.Drones.Where(drone => drone.At.Kind == PlaceKind.Station)) drone.At = here;
        foreach (var pet in state.Pets.Where(pet => pet.At.Kind == PlaceKind.Station)) pet.At = here;
        foreach (var blueprint in state.Blueprints.Where(blueprint => blueprint.At.Kind == PlaceKind.Station)) blueprint.At = here;
        foreach (var job in state.Jobs) job.Station = here.Id;
    }

    /// <summary>Sells the materials among <paramref name="goods"/> out of <paramref name="from"/> (<see cref="HangarRules.SellMaterials(HangarState, MaterialType, int, bool)"/>).</summary>
    public static HangarResult Sell(HangarState state, IReadOnlyCollection<Goods> goods, Place from, bool atOutpost)
    {
        if (state.Station == 0) return HangarError.NotDocked;
        if (!state.IsHere(from) || state.MaterialsAt(from) is not { } hold) return HangarError.NotHere;
        var total = default(Payment);
        var error = HangarError.NotOwned;
        foreach (var one in goods.Where(one => one.Kind == GoodsKind.Material && one.Type != 0))
        {
            var result = HangarRules.SellMaterials(state, (MaterialType)one.Type, Math.Max(0, one.Count), atOutpost, [hold]);
            if (result.Ok) total += result.Spent;
            else error = result.Error;
        }
        return total.IsNone ? error : new HangarResult(HangarError.None, total, "sell-materials");
    }
}
