namespace SpaceMMO.Shared.Economy;

/// <summary>A drone of a <see cref="SavedFitting"/>: its model and the lasers on it.</summary>
public sealed class FittedDrone
{
    public DroneType Type { get; set; }
    public List<ItemType> Lasers { get; set; } = [];
}
