namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Things kept by number (<see cref="Store"/>): <paramref name="Count"/> (0: all there are) of a kind; <paramref name="Type"/> is its
/// <see cref="MaterialType"/> or <see cref="PetModule"/>.
/// </summary>
public readonly record struct Goods(GoodsKind Kind, int Type, int Count = 0)
{
    public static Goods Of(MaterialType type, int count = 0) => new(GoodsKind.Material, (int)type, count);
    public static Goods Of(PetModule module, int count = 0) => new(GoodsKind.PetModule, (int)module, count);
}
