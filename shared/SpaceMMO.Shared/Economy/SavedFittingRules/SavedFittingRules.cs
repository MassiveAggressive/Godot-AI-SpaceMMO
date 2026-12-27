using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Named fittings (<see cref="HangarState.Fittings"/>): keeping what is on a ship, or what was tried out without owning it, putting one on a ship
/// of its model with the things within reach, and buying what is missing. Keeping, renaming and deleting work anywhere; putting one on
/// and buying only at a base station (the server's check).
/// </summary>
public static class SavedFittingRules
{
    public const int MaxFittings = 50;
    public const int MaxNameLength = 32;

    /// <summary>What is on a ship now, as a fitting without a name.</summary>
    public static SavedFitting Of(HangarState state, ShipId ship) => new()
    {
        Ship = state.TypeOf(ship),
        Weapons = Fitting.Fitted(state, ship).Select(item => item.Type).ToList(),
        Drones = state.DronesOf(ship).Select(drone => new FittedDrone
        {
            Type = drone.Type,
            Lasers = state.ItemsOnDrone(drone.Id, ship).Select(item => item.Type).ToList(),
        }).ToList(),
        Pet = state.PetOf(ship) is not null,
        PetLasers = state.ItemsOnPet(ship).Select(item => item.Type).ToList(),
        Modules = [.. state.PetOf(ship)?.Fitted ?? []],
    };

    /// <summary>
    /// Keeps a fitting: a new one (its id 0) or in place of the one with its id (to rename it, or to keep it with other things). What does not go on its
    /// ship is refused; that the pilot has the things, or the skills for them, does not matter.
    /// </summary>
    public static HangarResult Save(HangarState state, SavedFitting fitting)
    {
        fitting.Name = CleanName(fitting.Name);
        if (fitting.Name.Length == 0) return HangarError.InvalidName;
        if (!Fits(fitting)) return HangarError.NoFreeSlot;
        if (fitting.Id != 0)
        {
            var index = state.Fittings.FindIndex(other => other.Id == fitting.Id);
            if (index < 0) return HangarError.NoSuchFitting;
            state.Fittings[index] = fitting;
            return HangarError.None;
        }
        if (state.Fittings.Count >= MaxFittings) return HangarError.TooManyFittings;
        fitting.Id = state.NextItemId++;
        state.Fittings.Add(fitting);
        return HangarError.None;
    }

    public static HangarResult Delete(HangarState state, int id) =>
        state.Fittings.RemoveAll(fitting => fitting.Id == id) > 0 ? HangarError.None : HangarError.NoSuchFitting;

    /// <summary>A name as it is kept: no control characters, no space around it, not longer than <see cref="MaxNameLength"/>.</summary>
    public static string CleanName(string? name)
    {
        var clean = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return clean.Length <= MaxNameLength ? clean : clean[..MaxNameLength].Trim();
    }

    /// <summary>Whether everything of a fitting is known and has a slot on a ship of its model (with the best pet).</summary>
    public static bool Fits(SavedFitting fitting)
    {
        if (!ShipCatalog.IsPlayerShip(fitting.Ship)) return false;
        var stats = ShipCatalog.Get(fitting.Ship);
        return fitting.Weapons.TrueForAll(IsWeapon) && fitting.Weapons.Count <= stats.WeaponSlots
            && fitting.Drones.Count <= stats.DroneBays
            && fitting.Drones.TrueForAll(drone => DroneCatalog.IsKnown(drone.Type) && drone.Lasers.TrueForAll(IsLaser)
                && drone.Lasers.Count <= DroneCatalog.Get(drone.Type).Slots)
            && (fitting.Pet ? stats.PetBay : fitting.PetLasers.Count == 0 && fitting.Modules.Count == 0)
            && fitting.PetLasers.TrueForAll(IsLaser) && fitting.PetLasers.Count <= PetCatalog.LaserSlots(PetCatalog.MaxLevel)
            && fitting.Modules.TrueForAll(PetCatalog.IsKnown) && fitting.Modules.Distinct().Count() == fitting.Modules.Count
            && fitting.Modules.Count <= PetCatalog.ModuleSlots(PetCatalog.MaxLevel);
    }

    private static bool IsWeapon(ItemType type) => ItemCatalog.IsKnown(type) && ItemCatalog.Get(type).Slot == SlotKind.Weapon;
    private static bool IsLaser(ItemType type) => ItemCatalog.IsKnown(type) && DroneCatalog.Carries(ItemCatalog.Get(type).Category);

    /// <summary>Takes out of a loaded fitting what does not fit (any more); false if nothing sensible is left of it.</summary>
    internal static bool Trim(SavedFitting fitting)
    {
        if (!ShipCatalog.IsPlayerShip(fitting.Ship)) return false;
        var stats = ShipCatalog.Get(fitting.Ship);
        fitting.Name = CleanName(fitting.Name);
        if (fitting.Name.Length == 0) fitting.Name = stats.Name;
        fitting.Weapons = fitting.Weapons.Where(IsWeapon).Take(stats.WeaponSlots).ToList();
        fitting.Drones = fitting.Drones.Where(drone => DroneCatalog.IsKnown(drone.Type)).Take(stats.DroneBays).ToList();
        foreach (var drone in fitting.Drones) drone.Lasers = drone.Lasers.Where(IsLaser).Take(DroneCatalog.Get(drone.Type).Slots).ToList();
        fitting.Pet &= stats.PetBay;
        fitting.PetLasers = fitting.Pet ? fitting.PetLasers.Where(IsLaser).Take(PetCatalog.LaserSlots(PetCatalog.MaxLevel)).ToList() : [];
        fitting.Modules = fitting.Pet ? fitting.Modules.Where(PetCatalog.IsKnown).Distinct().Take(PetCatalog.ModuleSlots(PetCatalog.MaxLevel)).ToList() : [];
        return true;
    }

    /// <summary>What the layout older hangars saved had on <paramref name="ship"/> (null: nothing), named as the ship.</summary>
    internal static SavedFitting? FromLayout(HangarState state, OwnedShip ship, List<ItemPlacement> layout)
    {
        var places = layout.Select(place => (Item: state.FindItem(place.Id), Fit: place.Fits.Find(fit => fit.Ship == ship.Id)))
            .Where(place => place.Item is not null && place.Fit is not null).DistinctBy(place => place.Item).OrderBy(place => place.Fit!.Order)
            .Select(place => (place.Item!.Type, Fit: place.Fit!)).ToList();
        if (places.Count == 0) return null;
        var drones = ship.Drones.Concat(places.Where(place => place.Fit.Drone > 0).Select(place => place.Fit.Drone)).Distinct()
            .Select(state.FindDrone).OfType<OwnedDrone>();
        var fitting = new SavedFitting
        {
            Id = state.NextItemId++,
            Name = state.ShipName(ship.Id),
            Ship = ship.Type,
            Weapons = places.Where(place => place.Fit.OnShip).Select(place => place.Type).ToList(),
            Drones = drones.Select(drone => new FittedDrone
            {
                Type = drone.Type, Lasers = places.Where(place => place.Fit.Drone == drone.Id).Select(place => place.Type).ToList(),
            }).ToList(),
            Pet = ship.Pet != 0 || places.Exists(place => place.Fit.Pet),
            PetLasers = places.Where(place => place.Fit.Pet).Select(place => place.Type).ToList(),
            Modules = [.. state.PetOf(ship.Id)?.Fitted ?? []],
        };
        return Trim(fitting) ? fitting : null;
    }

    /// <summary>Everything a fitting takes, the kinds one after another.</summary>
    public static List<FittingPart> PartsOf(SavedFitting fitting)
    {
        var parts = fitting.Weapons.Concat(fitting.Drones.SelectMany(drone => drone.Lasers)).Concat(fitting.PetLasers)
            .GroupBy(type => type).Select(kind => new FittingPart(kind.Key, default, kind.Count())).ToList();
        parts.AddRange(fitting.Drones.GroupBy(drone => drone.Type).Select(kind => new FittingPart(kind.Key, default, kind.Count())));
        if (fitting.Pet) parts.Add(new FittingPart(Product.Pet, default, 1));
        parts.AddRange(fitting.Modules.Select(module => new FittingPart(default, module, 1)));
        return parts;
    }

    /// <summary>What of a fitting is not there to put on <paramref name="ship"/>: neither on it nor, free, within reach.</summary>
    public static List<FittingPart> Missing(HangarState state, SavedFitting fitting, ShipId ship)
    {
        var pet = fitting.Pet ? PetFor(state, fitting, ship) : null;
        return PartsOf(fitting).Select(part => part with
        {
            Count = part.Count - part.Product.Kind switch
            {
                ProductKind.Item => ItemsFor(state, (ItemType)part.Product.Type, ship).Count(),
                ProductKind.Drone => DronesFor(state, (DroneType)part.Product.Type, ship).Count(),
                ProductKind.Pet => pet is null ? 0 : 1,
                _ => pet?.Fitted.Contains(part.Module) == true || state.SpareModules(part.Module) > 0
                    || state.PetOf(ship)?.Fitted.Contains(part.Module) == true ? 1 : 0,
            },
        }).Where(part => part.Count > 0).ToList();
    }

    /// <summary>The items of a model a ship here can get: its own first, then those of the station, then those in holds.</summary>
    private static IEnumerable<OwnedItem> ItemsFor(HangarState state, ItemType type, ShipId ship) =>
        state.Items.Where(item => item.Type == type && (item.IsTakenIn(ship) || (item.IsStored && state.IsHere(item))))
            .OrderBy(item => item.IsTakenIn(ship) ? 0 : item.At.Kind == PlaceKind.Station ? 1 : 2);

    private static IEnumerable<OwnedDrone> DronesFor(HangarState state, DroneType type, ShipId ship) =>
        state.Drones.Where(drone => drone.Type == type && (state.ShipWith(drone)?.Id == ship || HangarRules.IsFree(state, drone)))
            .OrderBy(drone => state.ShipWith(drone) is null);

    /// <summary>The ship's own pet, or the free one with the most of the modules.</summary>
    private static OwnedPet? PetFor(HangarState state, SavedFitting fitting, ShipId ship) => state.PetOf(ship)
        ?? state.Pets.Where(pet => HangarRules.IsFree(state, pet)).MaxBy(pet => pet.Fitted.Count(fitting.Modules.Contains));

    /// <summary>
    /// Makes a ship's (<paramref name="to"/>; default the one flown) fitting this one, as far as its things are within reach and the skills allow them; what was on the ship and is not in it
    /// goes to the station's inventory.
    /// </summary>
    public static HangarResult Apply(HangarState state, int id, ShipId? to = null)
    {
        var ship = to ?? state.ActiveShip;
        if (Check(state, id, ship, out var fitting) is { Ok: false } refused) return refused;
        var owned = state.FindShip(ship)!;
        var had = state.Items.Where(item => item.IsTakenIn(ship)).ToHashSet();
        foreach (var item in had) state.TakeOff(item);

        // Its drones by model: those with the ship stay, the others go.
        var free = fitting.Drones.GroupBy(drone => drone.Type).ToDictionary(kind => kind.Key,
            kind => new Queue<OwnedDrone>(DronesFor(state, kind.Key, ship).Take(kind.Count())));
        var picked = free.Values.SelectMany(kind => kind).ToHashSet();
        foreach (var drone in state.DronesOf(ship).Where(drone => !picked.Contains(drone)).ToList()) HangarRules.SetShipDrone(state, drone.Id, false, ship);
        if (!fitting.Pet && owned.Pet != 0) HangarRules.SetShipPet(state, 0, false, ship);
        if (fitting.Pet && owned.Pet == 0 && PetFor(state, fitting, ship) is { } pet) HangarRules.SetShipPet(state, pet.Id, true, ship);

        OwnedItem? Next(ItemType type) => ItemsFor(state, type, ship).Where(item => item.IsStored).OrderBy(item => !had.Contains(item)).FirstOrDefault();
        foreach (var type in fitting.Weapons)
            if (Next(type) is { } item) HangarRules.Equip(state, item.Id, ship); // refused where a skill is missing: it stays in the inventory
        foreach (var wanted in fitting.Drones)
        {
            if (!free[wanted.Type].TryDequeue(out var drone)) continue;
            if (state.ShipWith(drone) is null && !HangarRules.SetShipDrone(state, drone.Id, true, ship).Ok) continue;
            foreach (var type in wanted.Lasers)
                if (Next(type) is { } item) HangarRules.EquipDrone(state, item.Id, drone.Id, ship);
        }
        if (fitting.Pet && state.PetOf(ship) is { } flying)
        {
            foreach (var module in flying.Fitted.Except(fitting.Modules).ToList()) HangarRules.FitPetModule(state, module, false, ship);
            foreach (var module in fitting.Modules.Except(flying.Fitted).ToList()) HangarRules.FitPetModule(state, module, true, ship);
            foreach (var type in fitting.PetLasers)
                if (Next(type) is { } item) HangarRules.EquipPet(state, item.Id, ship);
        }
        return new HangarResult(HangarError.None, LoadoutChanged: ship == state.ActiveShip);
    }

    /// <summary>Buys what is <see cref="Missing"/> of a fitting in the shop, all of it or nothing, and puts the fitting on.</summary>
    public static HangarResult BuyMissing(HangarState state, int id, ShipId? to = null)
    {
        var ship = to ?? state.ActiveShip;
        if (Check(state, id, ship, out var fitting) is { Ok: false } refused) return refused;
        var missing = Missing(state, fitting, ship);
        if (missing.Count == 0) return HangarError.NothingMissing;
        if (HangarRules.Locked(state, missing.SelectMany(NeedsOf).ToList()) is { } locked) return locked;
        var price = Worth.Sum(missing.Select(part => part.Price));
        if (state.Credits < price.Credits) return HangarError.NotEnoughCredits;
        if (state.Eter < price.Eter) return HangarError.NotEnoughEter;
        state.Credits -= price.Credits;
        state.Eter -= price.Eter;
        foreach (var part in missing)
            for (var i = 0; i < part.Count; i++)
                switch (part.Product.Kind)
                {
                    case ProductKind.Item: state.AddItem((ItemType)part.Product.Type); break;
                    case ProductKind.Drone: state.AddDrone((DroneType)part.Product.Type); break;
                    case ProductKind.Pet: state.AddPet(); break;
                    default: state.StoreAt(state.Storage)!.Add(part.Module, 1); break;
                }
        var applied = Apply(state, id, ship);
        return new HangarResult(HangarError.None, price, $"fitting:{string.Join(',', missing)}", LoadoutChanged: applied.LoadoutChanged);
    }

    /// <summary>The skills buying one of these asks for.</summary>
    public static IReadOnlyList<Requirement> NeedsOf(FittingPart part) => part.Product.Kind switch
    {
        ProductKind.Item => Requirements.For((ItemType)part.Product.Type),
        ProductKind.Drone => Requirements.For((DroneType)part.Product.Type),
        ProductKind.Pet => Requirements.Pet,
        _ => Requirements.For(part.Module),
    };

    private static HangarResult Check(HangarState state, int id, ShipId ship, out SavedFitting fitting)
    {
        fitting = state.Fittings.Find(other => other.Id == id)!;
        if (fitting is null) return HangarError.NoSuchFitting;
        if (state.FindShip(ship) is not { } owned) return HangarError.NotOwned;
        if (!state.ShipHere(ship)) return HangarError.NotHere;
        if (!state.AtBase) return state.Station == 0 ? HangarError.NotDocked : HangarError.NoHangar;
        return owned.Type == fitting.Ship ? HangarError.None : HangarError.WrongShip;
    }
}
