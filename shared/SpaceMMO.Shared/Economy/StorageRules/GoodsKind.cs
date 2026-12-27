namespace SpaceMMO.Shared.Economy;

/// <summary>The kinds of <see cref="Goods"/>. Values are part of the protocol.</summary>
public enum GoodsKind : byte
{
    Material = 1,
    PetModule = 2,
    Ammo = 3,
    /// <summary>Parts of the refinery (<see cref="Industry.PartType"/>).</summary>
    Part = 4,
}
