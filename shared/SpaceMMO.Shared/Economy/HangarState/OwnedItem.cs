using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// An item a pilot owns, and the one place it is in: fitted to a ship, one of its drones or its pet (<see cref="Fit"/>), or else kept
/// at a station or in a ship's hold (<see cref="At"/>).
/// </summary>
public sealed class OwnedItem
{
    /// <summary>Unique among the pilot's items (see <see cref="HangarState.NextItemId"/>).</summary>
    public int Id { get; set; }
    public ItemType Type { get; set; }
    /// <summary>What it is fitted to (null: nothing, it is <see cref="At"/> its place).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ItemFit? Fit { get; set; }
    /// <summary>Where it is kept while it is not fitted.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Place At { get; set; }

    /// <summary>
    /// Given with a starter ship (<see cref="HangarState.GiveStarterShip"/>): it is not sold or taken apart, and is gone when its ship is
    /// destroyed; otherwise giving it would make credits.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Free { get; set; }

    /// <summary>
    /// Only in hangars saved when an item could be fitted to several ships at once: one place for each
    /// (<see cref="HangarState.Normalize"/> keeps one).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ItemFit>? Fits { get; set; }

    /// <summary>Where on <paramref name="ship"/> it is (null: not on it).</summary>
    public ItemFit? FitOn(ShipId ship) => Fit is { } fit && fit.Ship == ship ? fit : null;

    /// <summary>Fitted to <paramref name="ship"/> itself.</summary>
    public bool IsIn(ShipId ship) => FitOn(ship) is { OnShip: true };

    /// <summary>The drone of <paramref name="ship"/> it is on, if any.</summary>
    public int? DroneIn(ShipId ship) => FitOn(ship) is { Drone: > 0 } fit ? fit.Drone : null;

    public bool IsOnDrone(int droneId, ShipId ship) => DroneIn(ship) == droneId;

    /// <summary>On the pet of <paramref name="ship"/>.</summary>
    public bool IsOnPet(ShipId ship) => FitOn(ship) is { Pet: true };

    /// <summary>Whether <paramref name="ship"/> uses it: on itself, a drone or the pet.</summary>
    public bool IsTakenIn(ShipId ship) => FitOn(ship) is not null;

    /// <summary>Fitted to nothing.</summary>
    [JsonIgnore]
    public bool IsStored => Fit is null;

    /// <summary>
    /// Fits it to <paramref name="ship"/> itself (<paramref name="drone"/> 0, no pet), a drone or the pet.
    /// <see cref="HangarState.Fit"/> does it on the ship as the last thing fitted there (<paramref name="order"/>).
    /// </summary>
    public void FitTo(ShipId ship, int drone = 0, bool pet = false, int order = 0)
    {
        Fit = new ItemFit { Ship = ship, Drone = pet ? 0 : drone, Pet = pet, Order = order };
        At = default;
    }

    /// <summary>Takes it off whatever it is on and keeps it at <paramref name="place"/>.</summary>
    public void KeepAt(Place place)
    {
        Fit = null;
        At = place;
    }
}
