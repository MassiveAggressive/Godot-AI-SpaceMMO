namespace SpaceMMO.Shared.Economy;

/// <summary>Laser ammunition. Values are part of the protocol and of saved hangars: never renumber.</summary>
public enum AmmoType : byte
{
    Standard = 1,
    Dense = 2,
    Plasma = 3,
}
