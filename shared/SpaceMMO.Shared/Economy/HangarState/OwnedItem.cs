using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An item a pilot owns, and where it is fitted in each configuration. Items are a shared pool: in a configuration
/// the same item can be fitted to any number of ships (<see cref="Ships1"/>, <see cref="Ships2"/>; only one ship flies
/// at a time), or else to one drone (<see cref="Drone1"/>, <see cref="Drone2"/>, by drone id; drones follow whichever
/// ship flies, so an item on a drone is on no ship in that configuration), or else to the pet (<see cref="Pet1"/>,
/// <see cref="Pet2"/>; the same). So in a configuration an item is used once: by the flying ship, a drone or the pet
/// (<see cref="IsTakenIn"/>); ships not flying do not count. The two configurations are independent.
/// </summary>
public sealed class OwnedItem
{
    private static readonly List<ShipType> NoShips = [];

    /// <summary>Unique among the pilot's items (see <see cref="HangarState.NextItemId"/>).</summary>
    public int Id { get; set; }
    public ItemType Type { get; set; }
    public int Level { get; set; }
    public List<ShipType> Ships1 { get; set; } = [];
    public List<ShipType> Ships2 { get; set; } = [];
    public int? Drone1 { get; set; }
    public int? Drone2 { get; set; }
    /// <summary>On the pet in configuration 1 / 2 (then on no ship or drone there).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet2 { get; set; }

    /// <summary>Hangars saved before the shared pool: the one ship per configuration (read, then moved to <see cref="Ships1"/>, <see cref="Ships2"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShipType? Ship1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShipType? Ship2 { get; set; }
    /// <summary>Hangars saved before configurations: the ship the item was on (read, then moved to <see cref="Ships1"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShipType? EquippedOn { get; set; }
    /// <summary>With <see cref="EquippedOn"/>, if ever written: configuration bits (1, 2 or both).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte Configs { get; set; }

    /// <summary>The ships the item is fitted to in configuration <paramref name="config"/>.</summary>
    public List<ShipType> ShipsIn(int config) => config == 2 ? Ships2 : config == 1 ? Ships1 : NoShips;

    public int? DroneIn(int config) => config == 2 ? Drone2 : config == 1 ? Drone1 : null;

    /// <summary>Whether the item is on the pet in configuration <paramref name="config"/>.</summary>
    public bool IsOnPet(int config) => config == 2 ? Pet2 : config == 1 && Pet1;

    /// <summary>Whether the item is fitted to anything in configuration <paramref name="config"/>.</summary>
    public bool IsUsedIn(int config) => ShipsIn(config).Count > 0 || DroneIn(config) is not null || IsOnPet(config);

    /// <summary>Fitted in neither configuration.</summary>
    [JsonIgnore]
    public bool IsStored => !IsUsedIn(1) && !IsUsedIn(2);

    public bool IsIn(ShipType ship, int config) => ShipsIn(config).Contains(ship);

    public bool IsOnDrone(int droneId, int config) => DroneIn(config) == droneId;

    /// <summary>Whether <paramref name="ship"/> uses the item in a configuration: fitted to it, or to a drone.</summary>
    public bool IsUsedBy(ShipType ship, int config) => IsIn(ship, config) || DroneIn(config) is not null;

    /// <summary>
    /// Whether the item is used in a configuration while <paramref name="ship"/> flies: on it, on a drone or on the
    /// pet. Such an item is not in the inventory then and cannot be fitted anywhere else in that configuration.
    /// </summary>
    public bool IsTakenIn(ShipType ship, int config) => IsUsedBy(ship, config) || IsOnPet(config);

    /// <summary>Fits the item to <paramref name="ship"/> in a configuration (taking it off a drone there).</summary>
    public void AddShip(int config, ShipType ship)
    {
        if (!HangarState.IsValidConfig(config)) return;
        SetDrone(config, null);
        SetPet(config, false);
        var ships = ShipsIn(config);
        if (!ships.Contains(ship)) ships.Add(ship);
    }

    public void RemoveShip(int config, ShipType ship) => ShipsIn(config).Remove(ship);

    /// <summary>Fits the item to drone <paramref name="droneId"/> in a configuration, taking it off every ship there.</summary>
    public void PutOnDrone(int config, int droneId)
    {
        if (!HangarState.IsValidConfig(config)) return;
        ShipsIn(config).Clear();
        SetPet(config, false);
        SetDrone(config, droneId);
    }

    /// <summary>Fits the item to the pet in a configuration (taking it off every ship and drone there), or off it.</summary>
    public void PutOnPet(int config, bool on)
    {
        if (!HangarState.IsValidConfig(config)) return;
        if (on)
        {
            ShipsIn(config).Clear();
            SetDrone(config, null);
        }
        SetPet(config, on);
    }

    private void SetPet(int config, bool on)
    {
        if (config == 1) Pet1 = on;
        else if (config == 2) Pet2 = on;
    }

    public void SetDrone(int config, int? droneId)
    {
        if (config == 1) Drone1 = droneId;
        else if (config == 2) Drone2 = droneId;
    }

    /// <summary>Moves the older single-ship places (<see cref="Ship1"/>, <see cref="Ship2"/>, <see cref="EquippedOn"/>) into the lists.</summary>
    internal void MigrateLegacy()
    {
        Ships1 ??= [];
        Ships2 ??= [];
        if (EquippedOn is { } ship)
        {
            var bits = Configs == 0 ? 1 : Configs;
            if ((bits & 1) != 0 && Ship1 is null && Drone1 is null) Ship1 = ship;
            if ((bits & 2) != 0 && Ship2 is null && Drone2 is null) Ship2 = ship;
        }
        if (Ship1 is { } first && Drone1 is null && !Ships1.Contains(first)) Ships1.Add(first);
        if (Ship2 is { } second && Drone2 is null && !Ships2.Contains(second)) Ships2.Add(second);
        Ship1 = Ship2 = EquippedOn = null;
        Configs = 0;
    }
}
