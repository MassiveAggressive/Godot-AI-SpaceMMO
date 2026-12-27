using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What things are worth, for the inventory and assets windows: ships, items, drones, pets and modules at the shop's price,
/// ammunition too, materials at what a station pays for them, parts at what is in them. An original blueprint is worth its price, a copy (which
/// is not sold anywhere) nothing. An estimate only; nothing is bought or sold at it.
/// </summary>
public static class Worth
{
    public static Payment Of(ItemType type) => Payment.Of(ItemCatalog.Get(type).Currency, ItemCatalog.Get(type).Price);

    /// <summary>An item: nothing if it was given for free (<see cref="OwnedItem.Free"/>).</summary>
    public static Payment Of(OwnedItem item) => item.Free ? default : Of(item.Type);

    public static Payment Of(AmmoType type, int count = 1) => new(Credits: AmmoCatalog.Get(type).PricePerRound * count);

    public static Payment Of(DroneType type) => new(Credits: DroneCatalog.Get(type).Price);

    public static Payment Of(PetModule module, int count = 1) => new(Credits: PetCatalog.ModulePrice(module) * count);

    public static Payment Of(MaterialType type, int count = 1) =>
        new(Credits: (long)MaterialCatalog.Get(type).SellPrice * count, Energy: (long)MaterialCatalog.Get(type).Energy * count);

    public static Payment Of(PartType type, int count = 1) => new(Credits: RefineCatalog.ValueOf(type) * count);

    public static Payment Of(OwnedBlueprint blueprint) => blueprint.IsCopy ? default : new(Credits: BlueprintCatalog.Price(blueprint.Product));

    /// <summary>A pet with its modules and what is in its hold.</summary>
    public static Payment Of(OwnedPet pet) => new Payment(Credits: PetCatalog.Price + pet.Fitted.Sum(PetCatalog.ModulePrice)) + Of(pet.Materials);

    private static Payment Of(IReadOnlyDictionary<MaterialType, int> materials) =>
        Sum(materials.Select(held => Of(held.Key, held.Value)));

    /// <summary>What is kept in a place, without what is fitted to a ship there.</summary>
    public static Payment In(HangarState state, Place place)
    {
        var worth = Of(state.MaterialsAt(place) ?? []);
        if (place.Kind == PlaceKind.Pet) return worth;
        return worth
            + Sum(state.StoreAt(place)?.PetModules.Select(held => Of(held.Key, held.Value)) ?? [])
            + Sum(state.Items.Where(item => item.IsStored && item.At == place).Select(Of))
            + Sum(state.StoreAt(place)?.Ammo.Select(held => Of(held.Key, held.Value)) ?? [])
            + Sum(state.StoreAt(place)?.Parts.Select(held => Of(held.Key, held.Value)) ?? [])
            + Sum(state.Blueprints.Where(blueprint => blueprint.At == place).Select(Of))
            + Sum(state.Drones.Where(drone => state.ShipWith(drone) is null && drone.At == place).Select(drone => Of(drone.Type)))
            + Sum(state.Pets.Where(pet => state.ShipWith(pet) is null && pet.At == place).Select(Of));
    }

    /// <summary>A ship with everything on it and in its hold.</summary>
    public static Payment Of(HangarState state, ShipId ship)
    {
        var on = HangarRules.LossOf(state, ship);
        return new Payment(Credits: ShipCatalog.Get(on.Type).Price) + Sum(on.Items.Select(Of)) + Sum(on.Drones.Select(drone => Of(drone.Type)))
            + (state.PetOf(ship) is { } pet ? Of(pet) : default)
            + In(state, Place.InShip(ship));
    }

    public static Payment Sum(IEnumerable<Payment> parts) => parts.Aggregate(default(Payment), (sum, part) => sum + part);
}
