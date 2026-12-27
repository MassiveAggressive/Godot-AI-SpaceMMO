using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A fitting tried out without owning it, as in EVE's simulation: a hangar of its own (<see cref="State"/>) with one ship of any model
/// at a base whose inventory always has one of everything that can be fitted, and the pilot's skills. The same rules put things on
/// the ship and take them off, so what it shows is what the real ship would be like. It is only on the client: nothing of it is
/// sent but the fitting, when it is kept (<see cref="ToFitting"/>).
/// </summary>
public sealed class FittingTrial
{
    public HangarState State { get; } = new() { Station = HangarState.DefaultHome };
    public ShipId Ship => State.ActiveShip;
    public ShipType Model => State.ActiveType;
    /// <summary>The kept fitting it started from (null: a ship as it was).</summary>
    public SavedFitting? From { get; }

    /// <summary>
    /// Starts with <paramref name="fitting"/> on the ship, whole: what the skills do not allow yet is on it too and does nothing.
    /// </summary>
    public FittingTrial(SkillState skills, SavedFitting fitting, SavedFitting? from = null)
    {
        From = from;
        State.Skills = skills;
        var ship = State.AddShip(fitting.Ship);
        State.ActiveShip = ship.Id;
        foreach (var type in fitting.Weapons) State.Fit(State.AddItem(type), ship.Id);
        foreach (var wanted in fitting.Drones)
        {
            var drone = State.AddDrone(wanted.Type);
            ship.Drones.Add(drone.Id);
            foreach (var type in wanted.Lasers) State.Fit(State.AddItem(type), ship.Id, drone.Id);
        }
        if (fitting.Pet)
        {
            var pet = State.AddPet();
            ship.Pet = pet.Id;
            pet.Fitted.AddRange(fitting.Modules);
            foreach (var type in fitting.PetLasers) State.Fit(State.AddItem(type), ship.Id, pet: true);
        }
        Restock();
    }

    /// <summary>Starts with what is on a ship of the pilot's.</summary>
    public static FittingTrial Of(HangarState state, ShipId ship) => new(state.Skills, SavedFittingRules.Of(state, ship));

    /// <summary>The same things on a ship of another model, as far as it has slots for them.</summary>
    public FittingTrial On(ShipType model)
    {
        var fitting = ToFitting();
        fitting.Ship = model;
        SavedFittingRules.Trim(fitting);
        return new FittingTrial(State.Skills, fitting);
    }

    public HangarResult PutOn(IReadOnlyCollection<int> keys, int place = LoadoutRules.Anywhere) => Changed(LoadoutRules.PutOn(State, keys, place, Ship));

    public HangarResult TakeOff(IReadOnlyCollection<int> keys) => Changed(LoadoutRules.TakeOff(State, keys, Ship));

    public HangarResult Clear() => Changed(HangarRules.UnequipAll(State, Ship));

    public HangarResult RemoveDrones() => Changed(HangarRules.SetShipDrone(State, 0, false, Ship));

    /// <summary>What is on the ship now, as a fitting without a name.</summary>
    public SavedFitting ToFitting() => SavedFittingRules.Of(State, Ship);

    private HangarResult Changed(HangarResult result)
    {
        Restock();
        return result;
    }

    /// <summary>One of everything in the inventory again: another of what was put on, no second of what came off.</summary>
    private void Restock()
    {
        foreach (var type in ItemCatalog.All)
        {
            var spare = State.Items.Where(item => item.Type == type && item.IsStored).ToList();
            if (spare.Count == 0) State.AddItem(type);
            foreach (var item in spare.Skip(1)) State.Items.Remove(item);
        }
        foreach (var type in DroneCatalog.All)
        {
            var spare = State.Drones.Where(drone => drone.Type == type && State.ShipWith(drone) is null).ToList();
            if (spare.Count == 0) State.AddDrone(type);
            foreach (var drone in spare.Skip(1)) State.Drones.Remove(drone);
        }
        var pets = State.Pets.Where(pet => State.ShipWith(pet) is null).ToList();
        if (pets.Count == 0) State.AddPet();
        foreach (var pet in pets.Skip(1)) State.Pets.Remove(pet);
        foreach (var pet in pets) pet.Fitted.Clear();
        var modules = State.StoreAt(State.Storage)!.PetModules;
        modules.Clear();
        foreach (var module in PetCatalog.Modules) modules[module] = 1;
    }
}
