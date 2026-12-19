using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An item a pilot owns, and where it is fitted. Items are a shared pool and every ship has its own layout
/// (<see cref="Fits"/>): while a ship flies an item sits on it, on one of the drones or on the pet
/// (<see cref="ItemFit"/>), at most once. What other ships do with the item does not matter to this one: only one ship
/// flies at a time, so the same item may be fitted to every ship (or to a drone of every ship).
/// </summary>
public sealed class OwnedItem
{
    /// <summary>Unique among the pilot's items (see <see cref="HangarState.NextItemId"/>).</summary>
    public int Id { get; set; }
    public ItemType Type { get; set; }
    public int Level { get; set; }
    /// <summary>Where the item is, at most one place per ship.</summary>
    public List<ItemFit> Fits { get; set; } = [];

    /// <summary>
    /// Hangars saved with two configurations: the layout of each. <see cref="MigrateLegacy"/> keeps the one that was
    /// in use.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemFit>? Fits1 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemFit>? Fits2 { get; set; }
    /// <summary>
    /// Hangars saved before every ship had its own drones and pet: the ships it was on, the drone or the pet (shared
    /// by every ship) per configuration.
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

    /// <summary>Where the item is while <paramref name="ship"/> flies (null: not in use there).</summary>
    public ItemFit? FitOn(ShipType ship) => Fits.Find(fit => fit.Ship == ship);

    /// <summary>The ships the item is fitted to themselves (not to their drones or pets).</summary>
    public List<ShipType> ShipsOn() => Fits.Where(fit => fit.OnShip).Select(fit => fit.Ship).ToList();

    /// <summary>Fitted to <paramref name="ship"/> itself.</summary>
    public bool IsIn(ShipType ship) => FitOn(ship) is { OnShip: true };

    /// <summary>The drone it is on while <paramref name="ship"/> flies, if any.</summary>
    public int? DroneIn(ShipType ship) => FitOn(ship) is { Drone: > 0 } fit ? fit.Drone : null;

    public bool IsOnDrone(int droneId, ShipType ship) => DroneIn(ship) == droneId;

    /// <summary>On the pet while <paramref name="ship"/> flies.</summary>
    public bool IsOnPet(ShipType ship) => FitOn(ship) is { Pet: true };

    /// <summary>
    /// Whether the item is used while <paramref name="ship"/> flies: on it, on a drone or on the pet. Such an item is
    /// not in that ship's inventory and cannot be fitted anywhere else for it.
    /// </summary>
    public bool IsTakenIn(ShipType ship) => FitOn(ship) is not null;

    /// <summary>Fitted nowhere.</summary>
    [JsonIgnore]
    public bool IsStored => Fits.Count == 0;

    /// <summary>Puts the item on <paramref name="ship"/> itself (<paramref name="drone"/> 0, no pet), a drone or the pet, for that ship.</summary>
    public void Place(ShipType ship, int drone = 0, bool pet = false)
    {
        TakeOff(ship);
        Fits.Add(new ItemFit { Ship = ship, Drone = pet ? 0 : drone, Pet = pet });
    }

    /// <summary>Takes the item off wherever it is while <paramref name="ship"/> flies.</summary>
    public bool TakeOff(ShipType ship) => Fits.RemoveAll(fit => fit.Ship == ship) > 0;

    /// <summary>Takes the item off drone <paramref name="droneId"/> for every ship (the drone was sold).</summary>
    public void TakeOffDrone(int droneId) => Fits.RemoveAll(fit => fit.Drone == droneId);

    /// <summary>
    /// Brings older places up to date. Older layouts (ships it was on; a drone or the pet, which every ship shared
    /// then and which become that drone or the pet for each of <paramref name="ships"/>) go into a layout per
    /// configuration first; of the two configurations only <paramref name="config"/>, the one in use, is kept.
    /// </summary>
    internal void MigrateLegacy(IReadOnlyList<ShipType> ships, int config)
    {
        Fits ??= [];
        if (EquippedOn is { } equipped)
        {
            var bits = Configs == 0 ? 1 : Configs;
            if ((bits & 1) != 0 && Ship1 is null && Drone1 is null) Ship1 = equipped;
            if ((bits & 2) != 0 && Ship2 is null && Drone2 is null) Ship2 = equipped;
        }
        if (Ship1 is { } first && Drone1 is null) (Ships1 ??= []).Add(first);
        if (Ship2 is { } second && Drone2 is null) (Ships2 ??= []).Add(second);
        var fits1 = Fits1 ?? [];
        var fits2 = Fits2 ?? [];
        Migrate(fits1, Ships1, Drone1, Pet1, ships);
        Migrate(fits2, Ships2, Drone2, Pet2, ships);
        if (Fits1 is not null || Fits2 is not null || fits1.Count > 0 || fits2.Count > 0)
        {
            Fits = (config == 2 ? fits2 : fits1).GroupBy(fit => fit.Ship).Select(group => group.First()).ToList();
        }
        Fits1 = Fits2 = null;
        Ships1 = Ships2 = null;
        Drone1 = Drone2 = null;
        Pet1 = Pet2 = false;
        Ship1 = Ship2 = EquippedOn = null;
        Configs = 0;
    }

    private static void Migrate(List<ItemFit> fits, List<ShipType>? onShips, int? drone, bool pet, IReadOnlyList<ShipType> ships)
    {
        void Add(ShipType ship, int droneId, bool onPet)
        {
            if (fits.Exists(fit => fit.Ship == ship)) return;
            fits.Add(new ItemFit { Ship = ship, Drone = onPet ? 0 : droneId, Pet = onPet });
        }

        if (drone is { } droneId && droneId > 0 || pet)
        {
            foreach (var ship in ships) Add(ship, drone ?? 0, pet && drone is null);
            return;
        }
        foreach (var ship in onShips ?? []) Add(ship, 0, false);
    }
}
