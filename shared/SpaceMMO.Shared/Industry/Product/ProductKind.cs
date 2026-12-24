namespace SpaceMMO.Shared.Industry;

/// <summary>What sort of thing a <see cref="Product"/> is. Values are part of the protocol and of saved hangars: never renumber one.</summary>
public enum ProductKind : byte
{
    Item = 1,
    Ship = 2,
    Drone = 3,
    Ammo = 4,
    Pet = 5,
}
