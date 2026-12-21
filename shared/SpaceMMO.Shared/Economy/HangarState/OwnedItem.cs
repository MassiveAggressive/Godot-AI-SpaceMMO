using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An item a pilot owns, and where it is fitted. Items are a shared pool and every ship has its own layout in each
/// configuration (<see cref="Fits1"/>, <see cref="Fits2"/>): while a ship flies an item sits on it, on one of the
/// drones or on the pet (<see cref="ItemFit"/>), at most once. What other ships do with the item does not matter to
/// this one: only one ship flies at a time, so the same item may be fitted to every ship (or to a drone of every ship).
/// The two configurations are independent too.
/// </summary>
public sealed class OwnedItem
{
    /// <summary>Unique among the pilot's items (see <see cref="HangarState.NextItemId"/>).</summary>
    public int Id { get; set; }
    public ItemType Type { get; set; }
    public int Level { get; set; }
    /// <summary>Where the item is in configuration 1 / 2, at most one place per ship.</summary>
    public List<ItemFit> Fits1 { get; set; } = [];
    public List<ItemFit> Fits2 { get; set; } = [];

    /// <summary>
    /// Hangars saved before every ship had its own drones and pet: the ships it was on, the drone or the pet (shared
    /// by every ship) per configuration. Read, then moved into the fits by <see cref="MigrateLegacy"/>.
    /// </summary>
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
    /// <summary>
    /// Hangars saved while there were no configurations (one layout per ship): that layout, which
    /// <see cref="MigrateLegacy"/> copies into both configurations.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemFit>? Fits { get; set; }
    /// <summary>Hangars saved before the shared pool: the one ship per configuration.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShipType? Ship1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShipType? Ship2 { get; set; }
    /// <summary>Hangars saved before configurations: the ship the item was on.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShipType? EquippedOn { get; set; }
    /// <summary>With <see cref="EquippedOn"/>, if ever written: configuration bits (1, 2 or both).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte Configs { get; set; }

    private static readonly List<ItemFit> NoFits = [];

    /// <summary>The places of the item in configuration <paramref name="config"/>, one per ship at most.</summary>
    public List<ItemFit> FitsIn(int config) => config == 2 ? Fits2 : config == 1 ? Fits1 : NoFits;

    /// <summary>Where the item is while <paramref name="ship"/> flies in a configuration (null: not in use there).</summary>
    public ItemFit? FitOn(ShipType ship, int config) => FitsIn(config).Find(fit => fit.Ship == ship);

    /// <summary>The ships the item is fitted to themselves (not to their drones or pets) in a configuration.</summary>
    public List<ShipType> ShipsOn(int config) => FitsIn(config).Where(fit => fit.OnShip).Select(fit => fit.Ship).ToList();

    /// <summary>Fitted to <paramref name="ship"/> itself in a configuration.</summary>
    public bool IsIn(ShipType ship, int config) => FitOn(ship, config) is { OnShip: true };

    /// <summary>The drone it is on while <paramref name="ship"/> flies in a configuration, if any.</summary>
    public int? DroneIn(ShipType ship, int config) => FitOn(ship, config) is { Drone: > 0 } fit ? fit.Drone : null;

    public bool IsOnDrone(int droneId, ShipType ship, int config) => DroneIn(ship, config) == droneId;

    /// <summary>On the pet while <paramref name="ship"/> flies in a configuration.</summary>
    public bool IsOnPet(ShipType ship, int config) => FitOn(ship, config) is { Pet: true };

    /// <summary>
    /// Whether the item is used in a configuration while <paramref name="ship"/> flies: on it, on a drone or on the
    /// pet. Such an item is not in that ship's inventory then and cannot be fitted anywhere else for it.
    /// </summary>
    public bool IsTakenIn(ShipType ship, int config) => FitOn(ship, config) is not null;

    /// <summary>Whether the item is fitted anywhere, for any ship, in configuration <paramref name="config"/>.</summary>
    public bool IsUsedIn(int config) => FitsIn(config).Count > 0;

    /// <summary>Fitted nowhere.</summary>
    [JsonIgnore]
    public bool IsStored => !IsUsedIn(1) && !IsUsedIn(2);

    /// <summary>Puts the item on <paramref name="ship"/> itself (<paramref name="drone"/> 0, no pet), a drone or the pet, for that ship.</summary>
    public void Place(int config, ShipType ship, int drone = 0, bool pet = false)
    {
        if (!HangarState.IsValidConfig(config)) return;
        TakeOff(config, ship);
        FitsIn(config).Add(new ItemFit { Ship = ship, Drone = pet ? 0 : drone, Pet = pet });
    }

    /// <summary>Takes the item off wherever it is while <paramref name="ship"/> flies in a configuration.</summary>
    public bool TakeOff(int config, ShipType ship) => FitsIn(config).RemoveAll(fit => fit.Ship == ship) > 0;

    /// <summary>Takes the item off drone <paramref name="droneId"/> for every ship (the drone was sold).</summary>
    public void TakeOffDrone(int droneId)
    {
        Fits1.RemoveAll(fit => fit.Drone == droneId);
        Fits2.RemoveAll(fit => fit.Drone == droneId);
    }

    /// <summary>
    /// Moves the older places into the fits: a single layout (<see cref="Fits"/>) into both configurations; the ships it was on; a drone or the pet, which every ship shared then,
    /// becomes that drone or the pet for each of <paramref name="ships"/> (so every ship flies as it did).
    /// </summary>
    internal void MigrateLegacy(IReadOnlyList<ShipType> ships)
    {
        Fits1 ??= [];
        Fits2 ??= [];
        if (Fits is { } single)
        {
            foreach (var fit in single)
            {
                if (FitOn(fit.Ship, 1) is null) Fits1.Add(fit.Copy());
                if (FitOn(fit.Ship, 2) is null) Fits2.Add(fit.Copy());
            }
            Fits = null;
        }
        if (EquippedOn is { } equipped)
        {
            var bits = Configs == 0 ? 1 : Configs;
            if ((bits & 1) != 0 && Ship1 is null && Drone1 is null) Ship1 = equipped;
            if ((bits & 2) != 0 && Ship2 is null && Drone2 is null) Ship2 = equipped;
        }
        if (Ship1 is { } first && Drone1 is null) (Ships1 ??= []).Add(first);
        if (Ship2 is { } second && Drone2 is null) (Ships2 ??= []).Add(second);
        Migrate(1, Ships1, Drone1, Pet1, ships);
        Migrate(2, Ships2, Drone2, Pet2, ships);
        Ships1 = Ships2 = null;
        Drone1 = Drone2 = null;
        Pet1 = Pet2 = false;
        Ship1 = Ship2 = EquippedOn = null;
        Configs = 0;
    }

    private void Migrate(int config, List<ShipType>? onShips, int? drone, bool pet, IReadOnlyList<ShipType> ships)
    {
        if (drone is { } droneId && droneId > 0 || pet)
        {
            foreach (var ship in ships)
                if (FitOn(ship, config) is null) Place(config, ship, drone ?? 0, pet && drone is null);
            return;
        }
        foreach (var ship in onShips ?? [])
            if (FitOn(ship, config) is null) Place(config, ship);
    }
}
