using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Several things put on a ship or taken off it at once (picked together in the inventory or the equipment): items,
/// drones, pets and pet modules. Each is named by a key: items, drones and pets by their id (all from one counter,
/// <see cref="HangarState.NextItemId"/>), a pet module by its kind as a negative number (<see cref="ModuleKey"/>).
/// <see cref="Plan"/> says what would go where, for the client to show and for <see cref="PutOn"/> to do; the single steps
/// are those of <see cref="HangarRules"/>.
/// </summary>
public static class LoadoutRules
{
    /// <summary>As the target of <see cref="PutOn"/>: wherever there is room.</summary>
    public const int Anywhere = 0;
    /// <summary>As the target of <see cref="PutOn"/>: the ship's own weapon slots (else a drone's or the pet's id).</summary>
    public const int ShipItself = -1;
    /// <summary>As the target of <see cref="PutOn"/>: the ship's drones, those that fly first.</summary>
    public const int Drones = -2;

    public static int ModuleKey(PetModule module) => -(int)module;

    /// <summary>The module a key stands for, or <see cref="PetModule.None"/>.</summary>
    public static PetModule ModuleOf(int key) => key < 0 && PetCatalog.IsKnown((PetModule)(-key)) ? (PetModule)(-key) : PetModule.None;

    /// <summary>
    /// Where each of the things would go: the drones, the pet and its modules first (what comes with them may go into their
    /// slots), then the items: to <paramref name="target"/> while it has room, else to the ship, its drones (those that fly
    /// first), its pet. An item in use on this ship only moves, and only to a target named. What finds no room, or what the
    /// skills do not allow, or is at another station or on another ship, is left out. The place of an item is <see cref="ShipItself"/> or the drone's or pet's id.
    /// </summary>
    public static List<(int Key, int Place)> Plan(HangarState state, IEnumerable<int> keys, int target = Anywhere, ShipId? ship = null)
    {
        var plan = new List<(int Key, int Place)>();
        var on = ship ?? state.ActiveShip;
        if (state.FindShip(on) is not { } owned || !state.ShipHere(on)) return plan;
        var stats = ShipCatalog.Get(owned.Type);
        var wanted = keys.Distinct().ToList();

        var drones = state.DronesOf(on).ToList();
        foreach (var drone in wanted.Select(state.FindDrone).OfType<OwnedDrone>())
        {
            if (!HangarRules.IsFree(state, drone) || drones.Count >= stats.DroneBays || !Requirements.Meets(state.Skills, Requirements.For(drone.Type))) continue;
            plan.Add((drone.Id, Anywhere));
            drones.Add(drone);
        }

        var pet = state.PetOf(on);
        if (stats.PetBay && Requirements.Meets(state.Skills, Requirements.Pet)
            && wanted.Select(state.FindPet).FirstOrDefault(other => other is not null && HangarRules.IsFree(state, other)) is { } newPet)
        {
            plan.Add((newPet.Id, Anywhere));
            pet = newPet;
        }
        if (pet is not null)
        {
            var slots = PetCatalog.ModuleSlots(state.PetLevel) - pet.Fitted.Count;
            foreach (var module in wanted.Select(ModuleOf).Where(module => module != PetModule.None))
            {
                if (slots <= 0 || pet.Fitted.Contains(module) || state.SpareModules(module) <= 0
                    || !Requirements.Meets(state.Skills, Requirements.For(module))) continue;
                plan.Add((ModuleKey(module), Anywhere));
                slots--;
            }
        }

        // Free slots of every place, in the order they fill.
        var places = new List<int> { ShipItself };
        var room = new Dictionary<int, int> { [ShipItself] = stats.WeaponSlots - state.ItemsOn(on).Count() };
        foreach (var drone in state.FlyingDronesOf(on).Concat(drones).DistinctBy(drone => drone.Id))
        {
            if (!Requirements.Meets(state.Skills, Requirements.For(drone.Type))) continue;
            places.Add(drone.Id);
            room[drone.Id] = DroneCatalog.Get(drone.Type).Slots - state.ItemsOnDrone(drone.Id, on).Count();
        }
        if (pet is not null && Requirements.Meets(state.Skills, Requirements.Pet))
        {
            places.Add(pet.Id);
            room[pet.Id] = PetCatalog.LaserSlots(state.PetLevel) - state.ItemsOnPet(on).Count();
        }
        foreach (var item in wanted.Select(state.FindItem).OfType<OwnedItem>())
        {
            var category = ItemCatalog.Get(item.Type).Category;
            bool Takes(int place) => room.GetValueOrDefault(place) > 0
                                     && (place == ShipItself || (place == pet?.Id ? PetCatalog.Carries(category) : DroneCatalog.Carries(category)));
            if (!state.CanUse(item.Type) || !state.IsHere(item) || (item.Fit is { } used && used.Ship != on)) continue;
            int? place = target != Anywhere && Takes(target) ? target : null;
            if (target == Drones && places.FindIndex(at => at != ShipItself && at != pet?.Id && Takes(at)) is >= 0 and var free) place = places[free];
            if (item.FitOn(on) is { } now)
            {
                var from = now.OnShip ? ShipItself : now.Pet ? pet?.Id ?? Anywhere : now.Drone;
                if (place is null || place == from || (target == Drones && drones.Exists(drone => drone.Id == from))) continue;
                if (room.ContainsKey(from)) room[from]++;
            }
            else if (places.FindIndex(Takes) is >= 0 and var first) place ??= places[first];
            if (place is not { } chosen) continue;
            room[chosen]--;
            plan.Add((item.Id, chosen));
        }
        return plan;
    }

    /// <summary>Puts the things on <paramref name="ship"/> as <see cref="Plan"/> says; refused only when nothing goes, with why the first does not.</summary>
    public static HangarResult PutOn(HangarState state, IReadOnlyCollection<int> keys, int target = Anywhere, ShipId? ship = null)
    {
        var on = ship ?? state.ActiveShip;
        var plan = Plan(state, keys, target, on);
        if (plan.Count == 0) return keys.Count == 0 ? HangarError.NotOwned : WhyNot(state, keys.First(), on);
        var changed = false;
        foreach (var (key, place) in plan)
        {
            if (place != Anywhere) state.TakeOff(state.FindItem(key)!); // on this ship already: it moves
            var result = place switch
            {
                Anywhere => PutOne(state, key, on),
                ShipItself => HangarRules.Equip(state, key, on),
                _ when state.FindPet(place) is not null => HangarRules.EquipPet(state, key, on),
                _ => HangarRules.EquipDrone(state, key, place, on),
            };
            changed |= result.LoadoutChanged || place != Anywhere;
        }
        return new HangarResult(HangarError.None, LoadoutChanged: changed && on == state.ActiveShip);
    }

    /// <summary>Why a single thing cannot be put on the ship now (<see cref="HangarError.None"/> if it can).</summary>
    public static HangarResult WhyNot(HangarState state, int key, ShipId? ship = null)
    {
        var on = ship ?? state.ActiveShip;
        if (Plan(state, [key], Anywhere, on).Count > 0) return HangarError.None;
        if (state.FindShip(on) is not { } owned) return HangarError.NotOwned;
        if (!state.ShipHere(on)) return HangarError.NotHere;
        var stats = ShipCatalog.Get(owned.Type);
        if (state.FindDrone(key) is { } drone)
            return stats.DroneBays == 0 ? HangarError.ShipTooWeak
                : owned.Drones.Contains(key) ? HangarError.AlreadyEquipped
                : owned.Drones.Count >= stats.DroneBays ? HangarError.TooManyOnShip
                : !HangarRules.IsFree(state, drone) ? Elsewhere(state.IsHere(drone))
                : TooLow(state, Requirements.For(drone.Type));
        if (state.FindPet(key) is { } other)
            return !stats.PetBay ? HangarError.ShipTooWeak : owned.Pet == key ? HangarError.AlreadyEquipped
                : !HangarRules.IsFree(state, other) ? Elsewhere(state.IsHere(other)) : TooLow(state, Requirements.Pet);
        if (ModuleOf(key) is not PetModule.None and var module)
        {
            if (state.PetOf(on) is not { } pet) return !stats.PetBay ? HangarError.ShipTooWeak : HangarError.PetNotOnShip;
            if (pet.Fitted.Contains(module)) return HangarError.AlreadyEquipped;
            return state.SpareModules(module) <= 0 ? HangarError.NotOwned
                : !Requirements.Meets(state.Skills, Requirements.For(module)) ? TooLow(state, Requirements.For(module))
                : HangarError.NoFreeSlot;
        }
        if (state.FindItem(key) is not { } item) return HangarError.NotOwned;
        return item.IsTakenIn(on) ? HangarError.AlreadyEquipped
            : item.Fit is not null || !state.IsHere(item) ? Elsewhere(state.IsHere(item))
            : !state.CanUse(item.Type) ? TooLow(state, Requirements.For(item.Type))
            : HangarError.NoFreeSlot;
    }

    private static HangarError Elsewhere(bool here) => here ? HangarError.OnOtherShip : HangarError.NotHere;

    /// <summary>The things of these that are on the ship: on itself, its drones and its pet, or the drones and the pet themselves.</summary>
    public static List<int> OnShip(HangarState state, IEnumerable<int> keys, ShipId? ship = null)
    {
        var on = ship ?? state.ActiveShip;
        var pet = state.PetOf(on);
        return keys.Distinct().Where(key =>
            key < 0 ? pet?.Fitted.Contains(ModuleOf(key)) == true
            : state.FindItem(key)?.IsTakenIn(on) == true || pet?.Id == key || state.FindShip(on)?.Drones.Contains(key) == true).ToList();
    }

    /// <summary>Takes the things off <paramref name="ship"/>, back to the inventory; what is not on it is skipped.</summary>
    public static HangarResult TakeOff(HangarState state, IReadOnlyCollection<int> keys, ShipId? ship = null)
    {
        var on = ship ?? state.ActiveShip;
        if (!state.ShipHere(on)) return HangarError.NotHere;
        var there = OnShip(state, keys, on);
        if (there.Count == 0) return HangarError.NotEquipped;
        // The modules before the pet they are in.
        foreach (var key in there.OrderBy(key => key))
        {
            if (key < 0) HangarRules.FitPetModule(state, ModuleOf(key), false, on);
            else if (state.FindItem(key) is { } item) state.TakeOff(item);
            else if (state.FindDrone(key) is not null) HangarRules.SetShipDrone(state, key, false, on);
            else HangarRules.SetShipPet(state, key, false, on);
        }
        return new HangarResult(HangarError.None, LoadoutChanged: on == state.ActiveShip);
    }

    private static HangarResult PutOne(HangarState state, int key, ShipId ship) =>
        key < 0 ? HangarRules.FitPetModule(state, ModuleOf(key), true, ship)
        : state.FindDrone(key) is not null ? HangarRules.SetShipDrone(state, key, true, ship)
        : HangarRules.SetShipPet(state, key, true, ship);

    private static HangarResult TooLow(HangarState state, IReadOnlyList<Requirement> needs) =>
        HangarRules.Locked(state, needs) ?? HangarError.NoFreeSlot;
}
