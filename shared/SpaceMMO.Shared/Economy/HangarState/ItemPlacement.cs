using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>Where one item was fitted in both configurations, as kept by a saved layout (<see cref="HangarState.SavedLayout"/>).</summary>
public sealed class ItemPlacement
{
    public int Id { get; set; }
    public List<ItemFit> Fits1 { get; set; } = [];
    public List<ItemFit> Fits2 { get; set; } = [];

    /// <summary>Layouts saved before every ship had its own drones and pet (moved into the fits when restored).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ShipType>? Ships1 { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<ShipType>? Ships2 { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Drone1 { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Drone2 { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet1 { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet2 { get; set; }

    public List<ItemFit> FitsIn(int config) => config == 2 ? Fits2 : Fits1;

    public static ItemPlacement Of(OwnedItem item) => new()
    {
        Id = item.Id,
        Fits1 = item.Fits1.Select(fit => fit.Copy()).ToList(),
        Fits2 = item.Fits2.Select(fit => fit.Copy()).ToList(),
    };

    /// <summary>Moves an older saved place into the fits, as <see cref="OwnedItem"/> does.</summary>
    internal void MigrateLegacy(IReadOnlyList<ShipType> ships)
    {
        if (Ships1 is null && Ships2 is null && Drone1 is null && Drone2 is null && !Pet1 && !Pet2) return;
        var item = new OwnedItem { Ships1 = Ships1, Ships2 = Ships2, Drone1 = Drone1, Drone2 = Drone2, Pet1 = Pet1, Pet2 = Pet2 };
        item.MigrateLegacy(ships);
        Fits1 = item.Fits1;
        Fits2 = item.Fits2;
        Ships1 = Ships2 = null;
        Drone1 = Drone2 = null;
        Pet1 = Pet2 = false;
    }
}
