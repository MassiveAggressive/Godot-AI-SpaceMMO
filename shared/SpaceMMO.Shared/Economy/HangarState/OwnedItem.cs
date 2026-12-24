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
    /// <summary>Where the item is, at most one place per ship.</summary>
    public List<ItemFit> Fits { get; set; } = [];

    /// <summary>Where the item is while <paramref name="ship"/> flies (null: not in use there).</summary>
    public ItemFit? FitOn(ShipId ship) => Fits.Find(fit => fit.Ship == ship);

    /// <summary>The ships the item is fitted to themselves (not to their drones or pets).</summary>
    public List<ShipId> ShipsOn() => Fits.Where(fit => fit.OnShip).Select(fit => fit.Ship).ToList();

    /// <summary>Fitted to <paramref name="ship"/> itself.</summary>
    public bool IsIn(ShipId ship) => FitOn(ship) is { OnShip: true };

    /// <summary>The drone it is on while <paramref name="ship"/> flies, if any.</summary>
    public int? DroneIn(ShipId ship) => FitOn(ship) is { Drone: > 0 } fit ? fit.Drone : null;

    public bool IsOnDrone(int droneId, ShipId ship) => DroneIn(ship) == droneId;

    /// <summary>On the pet while <paramref name="ship"/> flies.</summary>
    public bool IsOnPet(ShipId ship) => FitOn(ship) is { Pet: true };

    /// <summary>
    /// Whether the item is used while <paramref name="ship"/> flies: on it, on a drone or on the pet. Such an item is
    /// not in that ship's inventory and cannot be fitted anywhere else for it.
    /// </summary>
    public bool IsTakenIn(ShipId ship) => FitOn(ship) is not null;

    /// <summary>Fitted nowhere.</summary>
    [JsonIgnore]
    public bool IsStored => Fits.Count == 0;

    /// <summary>
    /// Puts the item on <paramref name="ship"/> itself (<paramref name="drone"/> 0, no pet), a drone or the pet, for that ship.
    /// <see cref="HangarState.Fit"/> does it on the ship as the last thing fitted there (<paramref name="order"/>).
    /// </summary>
    public void Place(ShipId ship, int drone = 0, bool pet = false, int order = 0)
    {
        TakeOff(ship);
        Fits.Add(new ItemFit { Ship = ship, Drone = pet ? 0 : drone, Pet = pet, Order = order });
    }

    /// <summary>Takes the item off wherever it is while <paramref name="ship"/> flies.</summary>
    public bool TakeOff(ShipId ship) => Fits.RemoveAll(fit => fit.Ship == ship) > 0;

    /// <summary>Takes the item off drone <paramref name="droneId"/> for every ship (the drone was sold).</summary>
    public void TakeOffDrone(int droneId) => Fits.RemoveAll(fit => fit.Drone == droneId);
}
