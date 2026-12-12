namespace SpaceMMO.Shared.Economy;

/// <summary>An item a pilot owns. <see cref="EquippedOn"/> is the ship it is fitted to, or null in storage.</summary>
public sealed class OwnedItem
{
    /// <summary>Unique among the pilot's items (see <see cref="HangarState.NextItemId"/>).</summary>
    public int Id { get; set; }
    public ItemType Type { get; set; }
    public int Level { get; set; }
    public Gameplay.ShipType? EquippedOn { get; set; }
}
