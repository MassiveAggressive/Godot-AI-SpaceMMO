namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An item a pilot owns. <see cref="EquippedOn"/> is the ship it is fitted to, or null in storage; on that ship it is
/// in the configurations whose bits <see cref="Configs"/> has (<see cref="HangarState.ConfigBit"/>): one item can be
/// in both configurations of its ship.
/// </summary>
public sealed class OwnedItem
{
    /// <summary>Unique among the pilot's items (see <see cref="HangarState.NextItemId"/>).</summary>
    public int Id { get; set; }
    public ItemType Type { get; set; }
    public int Level { get; set; }
    public Gameplay.ShipType? EquippedOn { get; set; }
    /// <summary>Configuration bits on <see cref="EquippedOn"/>. Hangars saved before configurations read as 1.</summary>
    public byte Configs { get; set; } = 1;

    public bool IsIn(Gameplay.ShipType ship, int config) =>
        EquippedOn == ship && (Configs & HangarState.ConfigBit(config)) != 0;
}
