using SpaceMMO.Shared.Industry;

namespace SpaceMMO.Shared.Economy;

/// <summary><paramref name="Count"/> of something a <see cref="SavedFitting"/> takes: an item, drone or pet, or (<paramref name="Module"/>) a pet module.</summary>
public readonly record struct FittingPart(Product Product, PetModule Module, int Count)
{
    /// <summary>What buying them in the shop costs.</summary>
    public Payment Price => Product.Kind switch
    {
        ProductKind.Item => Payment.Of(ItemCatalog.Get((ItemType)Product.Type).Currency, ItemCatalog.Get((ItemType)Product.Type).Price * Count),
        ProductKind.Drone => new Payment(Credits: DroneCatalog.Get((DroneType)Product.Type).Price * Count),
        ProductKind.Pet => new Payment(Credits: PetCatalog.Price * Count),
        _ => new Payment(Credits: PetCatalog.ModulePrice(Module) * Count),
    };

    /// <summary>Its name as players see it.</summary>
    public string Name => Product.Kind switch
    {
        ProductKind.Item => ItemCatalog.Get((ItemType)Product.Type).Name,
        ProductKind.Drone => $"{DroneCatalog.Get((DroneType)Product.Type).Name} dronu",
        ProductKind.Pet => PetCatalog.Name,
        _ => $"{PetCatalog.ModuleName(Module)} modülü",
    };

    /// <summary>For the transaction log: "Laser1x3".</summary>
    public override string ToString() => $"{Product.Kind switch
    {
        ProductKind.Item => ((ItemType)Product.Type).ToString(),
        ProductKind.Drone => ((DroneType)Product.Type).ToString(),
        ProductKind.Pet => "pet",
        _ => Module.ToString(),
    }}x{Count}";
}
