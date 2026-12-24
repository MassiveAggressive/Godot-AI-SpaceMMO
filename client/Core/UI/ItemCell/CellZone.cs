namespace SpaceMMO.Client.UI;

/// <summary>Which grid an <see cref="ItemCell"/> belongs to: the inventory, a slot group of the active ship, a drone or the pet.</summary>
public enum CellZone
{
    Inventory,
    /// <summary>The ship's weapon slots.</summary>
    Weapons,
    Drone,
    Pet,
}
