using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An item a pilot owns, and where it is fitted in each configuration: on a ship (<see cref="Ship1"/>,
/// <see cref="Ship2"/>), on a drone (<see cref="Drone1"/>, <see cref="Drone2"/>, by drone id) or nowhere. The two
/// configurations are independent: an item can be on the ship in one and on a drone in the other.
/// </summary>
public sealed class OwnedItem
{
    /// <summary>Unique among the pilot's items (see <see cref="HangarState.NextItemId"/>).</summary>
    public int Id { get; set; }
    public ItemType Type { get; set; }
    public int Level { get; set; }
    public ShipType? Ship1 { get; set; }
    public ShipType? Ship2 { get; set; }
    public int? Drone1 { get; set; }
    public int? Drone2 { get; set; }

    /// <summary>Hangars saved before configurations: the ship the item was on (read, then moved to <see cref="Ship1"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShipType? EquippedOn { get; set; }
    /// <summary>With <see cref="EquippedOn"/>, if ever written: configuration bits (1, 2 or both).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte Configs { get; set; }

    public ShipType? ShipIn(int config) => config == 2 ? Ship2 : config == 1 ? Ship1 : null;

    public int? DroneIn(int config) => config == 2 ? Drone2 : config == 1 ? Drone1 : null;

    /// <summary>Whether the item is fitted to anything in configuration <paramref name="config"/>.</summary>
    public bool IsUsedIn(int config) => ShipIn(config) is not null || DroneIn(config) is not null;

    /// <summary>Fitted in neither configuration.</summary>
    [JsonIgnore]
    public bool IsStored => !IsUsedIn(1) && !IsUsedIn(2);

    public bool IsIn(ShipType ship, int config) => ShipIn(config) == ship;

    public bool IsOnDrone(int droneId, int config) => DroneIn(config) == droneId;

    /// <summary>Puts the item on <paramref name="ship"/> or on drone <paramref name="drone"/> (or nowhere) in a configuration.</summary>
    public void Place(int config, ShipType? ship, int? drone)
    {
        if (config == 1)
        {
            Ship1 = ship;
            Drone1 = drone;
        }
        else if (config == 2)
        {
            Ship2 = ship;
            Drone2 = drone;
        }
    }

    /// <summary>Moves the old <see cref="EquippedOn"/> and <see cref="Configs"/> into the per-configuration places.</summary>
    internal void MigrateLegacy()
    {
        if (EquippedOn is { } ship)
        {
            var bits = Configs == 0 ? 1 : Configs;
            if ((bits & 1) != 0 && !IsUsedIn(1)) Ship1 = ship;
            if ((bits & 2) != 0 && !IsUsedIn(2)) Ship2 = ship;
        }
        EquippedOn = null;
        Configs = 0;
    }
}
