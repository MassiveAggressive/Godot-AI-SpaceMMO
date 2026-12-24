using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// Something that can be built: its kind and, within it, its model (the number of the item, ship, drone or ammunition
/// type; 0 for the pet). In commands it goes as one number (<see cref="ToId"/>).
/// </summary>
public readonly record struct Product(ProductKind Kind, int Type)
{
    private const int KindFactor = 1000;

    public static readonly Product Pet = new(ProductKind.Pet, 0);

    public static implicit operator Product(ItemType type) => new(ProductKind.Item, (int)type);
    public static implicit operator Product(ShipType type) => new(ProductKind.Ship, (int)type);
    public static implicit operator Product(DroneType type) => new(ProductKind.Drone, (int)type);
    public static implicit operator Product(AmmoType type) => new(ProductKind.Ammo, (int)type);

    public int ToId() => (int)Kind * KindFactor + Type;

    /// <summary>The product a command names (it may be none that exists: <see cref="BlueprintCatalog.IsKnown"/>).</summary>
    public static Product FromId(int id) =>
        id is < 0 or > byte.MaxValue * KindFactor ? default : new((ProductKind)(id / KindFactor), id % KindFactor);

    /// <summary>For the transaction log: "item:Laser1".</summary>
    public override string ToString() => Kind switch
    {
        ProductKind.Item => $"item:{(ItemType)Type}",
        ProductKind.Ship => $"ship:{(ShipType)Type}",
        ProductKind.Drone => $"drone:{(DroneType)Type}",
        ProductKind.Ammo => $"ammo:{(AmmoType)Type}",
        ProductKind.Pet => "pet",
        _ => $"{Kind}:{Type}",
    };
}
