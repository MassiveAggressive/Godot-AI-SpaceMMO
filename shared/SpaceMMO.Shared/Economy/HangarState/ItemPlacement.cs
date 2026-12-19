using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>Where one item was fitted, as kept by a saved layout (<see cref="HangarState.SavedLayout"/>).</summary>
public sealed class ItemPlacement
{
    public int Id { get; set; }
    public List<ItemFit> Fits { get; set; } = [];

    /// <summary>Layouts saved with two configurations, or before every ship had its own drones and pet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemFit>? Fits1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemFit>? Fits2 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ShipType>? Ships1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ShipType>? Ships2 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Drone1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Drone2 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet2 { get; set; }

    public static ItemPlacement Of(OwnedItem item) => new()
    {
        Id = item.Id,
        Fits = item.Fits.Select(fit => fit.Copy()).ToList(),
    };

    /// <summary>Moves an older saved place into the fits, as <see cref="OwnedItem"/> does.</summary>
    internal void MigrateLegacy(IReadOnlyList<ShipType> ships, int config)
    {
        if (Fits1 is null && Fits2 is null && Ships1 is null && Ships2 is null && Drone1 is null && Drone2 is null
            && !Pet1 && !Pet2) return;
        var item = new OwnedItem
        {
            Fits1 = Fits1, Fits2 = Fits2, Ships1 = Ships1, Ships2 = Ships2,
            Drone1 = Drone1, Drone2 = Drone2, Pet1 = Pet1, Pet2 = Pet2,
        };
        item.MigrateLegacy(ships, config);
        Fits = item.Fits;
        Fits1 = Fits2 = null;
        Ships1 = Ships2 = null;
        Drone1 = Drone2 = null;
        Pet1 = Pet2 = false;
    }
}
