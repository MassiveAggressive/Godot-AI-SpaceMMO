using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>Where one item was fitted in both configurations, as kept by a saved layout (<see cref="HangarState.SavedLayout"/>).</summary>
public sealed class ItemPlacement
{
    public int Id { get; set; }
    public List<ShipType> Ships1 { get; set; } = [];
    public List<ShipType> Ships2 { get; set; } = [];
    public int? Drone1 { get; set; }
    public int? Drone2 { get; set; }
    public bool Pet1 { get; set; }
    public bool Pet2 { get; set; }

    public static ItemPlacement Of(OwnedItem item) => new()
    {
        Id = item.Id,
        Ships1 = [.. item.Ships1],
        Ships2 = [.. item.Ships2],
        Drone1 = item.Drone1,
        Drone2 = item.Drone2,
        Pet1 = item.Pet1,
        Pet2 = item.Pet2,
    };
}
