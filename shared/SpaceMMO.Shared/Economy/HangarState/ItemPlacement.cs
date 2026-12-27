namespace SpaceMMO.Shared.Economy;

/// <summary>Where one item was fitted, as older hangars kept it in a saved layout (<see cref="HangarState.OldLayout"/>).</summary>
public sealed class ItemPlacement
{
    public int Id { get; set; }
    /// <summary>One place; in layouts saved when ships shared items, one for each ship.</summary>
    public List<ItemFit> Fits { get; set; } = [];
}
