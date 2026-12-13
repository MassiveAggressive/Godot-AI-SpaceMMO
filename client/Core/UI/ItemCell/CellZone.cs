namespace SpaceMMO.Client.UI;

/// <summary>Which grid an <see cref="ItemCell"/> belongs to: the inventory, a slot group of the active ship, or a drone.</summary>
public enum CellZone
{
    Inventory,
    Lasers,
    Generators,
    Drone,
    RocketLauncher,
    MultiLauncher,
}
