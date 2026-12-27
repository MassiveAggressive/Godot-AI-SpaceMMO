using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What is left of a destroyed ship, for whoever takes it: about half of what was on it, its drones and pet, and in their holds. Things
/// from here are new ones in the hangar of the pilot who takes them.
/// </summary>
public sealed class Wreckage
{
    /// <summary>The chance of each thing, and of each kind of goods as a whole, to be left.</summary>
    public const double KeptShare = 0.5;

    public List<ItemType> Items { get; init; } = [];
    public List<DroneType> Drones { get; init; } = [];
    public int Pets { get; private set; }
    /// <summary>Blueprints that were in the hold, with what they were researched to.</summary>
    public List<OwnedBlueprint> Blueprints { get; init; } = [];
    public Store Goods { get; init; } = new();

    public bool IsEmpty => Items.Count == 0 && Drones.Count == 0 && Pets == 0 && Blueprints.Count == 0 && Goods.IsEmpty;

    /// <summary>
    /// What the ship flown would leave if it were destroyed now, each thing by the luck of <paramref name="random"/>. What was given for free
    /// (<see cref="OwnedItem.Free"/>) never is. Changes nothing: <see cref="HangarRules.LoseShip"/> takes it all away.
    /// </summary>
    public static Wreckage Of(HangarState state, Random random)
    {
        var ship = state.ActiveShip;
        bool Kept() => random.NextDouble() < KeptShare;
        var left = new Wreckage
        {
            Items = state.Items.Where(item => !item.Free && (item.IsTakenIn(ship) || item.At.IsIn(ship)) && Kept()).Select(item => item.Type).ToList(),
            Drones = state.Drones.Where(drone => (state.ShipWith(drone)?.Id == ship || drone.At.IsIn(ship)) && Kept()).Select(drone => drone.Type).ToList(),
            Blueprints = state.Blueprints.Where(blueprint => blueprint.At.IsIn(ship) && Kept()).ToList(),
        };
        foreach (var pet in state.Pets.Where(pet => state.ShipWith(pet)?.Id == ship || pet.At.IsIn(ship)))
        {
            if (Kept()) left.Pets++;
            foreach (var module in pet.Fitted.Where(_ => Kept())) left.Goods.Add(module, 1);
            foreach (var (type, units) in pet.Materials.Where(_ => Kept())) left.Goods.Add(type, units);
        }
        foreach (var (type, units) in state.Hold.Materials.Where(_ => Kept())) left.Goods.Add(type, units);
        foreach (var (module, count) in state.Hold.PetModules.Where(_ => Kept())) left.Goods.Add(module, count);
        foreach (var (type, rounds) in state.Hold.Ammo.Where(_ => Kept())) left.Goods.Add(type, rounds);
        foreach (var (type, count) in state.Hold.Parts.Where(_ => Kept())) left.Goods.Add(type, count);
        return left;
    }

    /// <summary>
    /// Moves what fits into the hold of the ship the pilot flies, the most valuable things first; the rest stays. Returns what was taken, for
    /// the transaction log ("" : nothing).
    /// </summary>
    public string TakeInto(HangarState state)
    {
        var hold = Place.InShip(state.ActiveShip);
        var room = state.RoomAt(hold);
        var taken = new List<string>();

        bool Fits(long volume)
        {
            if (volume > room) return false;
            room -= volume;
            return true;
        }

        foreach (var blueprint in Blueprints.OrderBy(blueprint => blueprint.IsCopy).ThenByDescending(blueprint => BlueprintCatalog.Price(blueprint.Product)).ToList())
        {
            if ((blueprint.IsCopy && IndustryRules.CopyRoom(state) <= 0) || !Fits(OwnedBlueprint.Volume)) continue;
            Blueprints.Remove(blueprint);
            state.Blueprints.Add(new OwnedBlueprint
            {
                Id = state.NextItemId++, Product = blueprint.Product, RunsLeft = blueprint.RunsLeft,
                MaterialLevel = blueprint.MaterialLevel, TimeLevel = blueprint.TimeLevel, At = hold,
            });
            taken.Add(blueprint.IsCopy ? $"copy:{blueprint.Product}:{blueprint.RunsLeft}" : $"blueprint:{blueprint.Product}");
        }
        foreach (var type in Items.OrderByDescending(type => ItemCatalog.Get(type).Currency).ThenByDescending(type => ItemCatalog.Get(type).Price).ToList())
        {
            if (!Fits(ItemCatalog.Get(type).Volume)) continue;
            Items.Remove(type);
            state.AddItem(type, hold);
            taken.Add(type.ToString());
        }
        foreach (var type in Drones.OrderByDescending(type => DroneCatalog.Get(type).Price).ToList())
        {
            if (!Fits(DroneCatalog.Get(type).Volume)) continue;
            Drones.Remove(type);
            state.AddDrone(type, hold);
            taken.Add(type.ToString());
        }
        while (Pets > 0 && Fits(PetCatalog.Volume))
        {
            Pets--;
            state.AddPet(hold);
            taken.Add("pet");
        }
        var parts = taken.GroupBy(what => what).Select(group => $"{group.Key}x{group.Count()}").ToList();
        foreach (var type in Goods.Ammo.Keys.ToList())
            if (StorageRules.MoveAmmo(Goods, state.Hold, type, 0, ref room, out var moved) == HangarError.None) parts.Add($"{type}x{moved}");
        foreach (var module in Goods.PetModules.Keys.ToList())
        {
            var count = Store.Take(Goods.PetModules, module, (int)Math.Min(int.MaxValue, room / PetCatalog.ModuleVolume));
            if (count == 0) continue;
            room -= (long)count * PetCatalog.ModuleVolume;
            state.Hold.Add(module, count);
            parts.Add($"{module}x{count}");
        }
        foreach (var type in Goods.Parts.Keys.OrderByDescending(RefineCatalog.ValueOf).ToList())
        {
            var count = Store.Take(Goods.Parts, type, (int)Math.Min(int.MaxValue, room));
            if (count == 0) continue;
            room -= count;
            state.Hold.Add(type, count);
            parts.Add($"{type}x{count}");
        }
        foreach (var type in Goods.Materials.Keys.OrderByDescending(type => MaterialCatalog.Get(type).SellPrice).ToList())
        {
            var units = Store.Take(Goods.Materials, type, (int)Math.Min(int.MaxValue, room));
            if (units == 0) continue;
            room -= units;
            state.Hold.Add(type, units);
            parts.Add($"{type}x{units}");
        }
        return string.Join(',', parts);
    }
}
