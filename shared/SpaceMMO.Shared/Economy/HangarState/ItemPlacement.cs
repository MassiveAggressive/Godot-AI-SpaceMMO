namespace SpaceMMO.Shared.Economy;

/// <summary>Where one item was fitted, as kept by a saved layout (<see cref="HangarState.SavedLayout"/>).</summary>
public sealed class ItemPlacement
{
    public int Id { get; set; }
    public List<ItemFit> Fits { get; set; } = [];

    public static ItemPlacement Of(OwnedItem item) => new()
    {
        Id = item.Id,
        Fits = item.Fits.Select(fit => fit.Copy()).ToList(),
    };
}
