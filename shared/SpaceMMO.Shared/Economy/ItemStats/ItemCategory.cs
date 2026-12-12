namespace SpaceMMO.Shared.Economy;

/// <summary>What an item does. Lasers go into laser slots; shields and engines into generator slots.</summary>
public enum ItemCategory : byte
{
    Laser = 1,
    Shield = 2,
    Engine = 3,
}
