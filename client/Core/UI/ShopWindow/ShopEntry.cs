namespace SpaceMMO.Client.UI;

/// <summary>Something the shop lists: the section says what <see cref="Type"/> is (ship, drone, item or ammo type).</summary>
public readonly record struct ShopEntry(ShopSection Section, int Type);
