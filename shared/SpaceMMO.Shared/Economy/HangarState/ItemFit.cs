using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What an item is fitted to: <see cref="Ship"/> itself, one of its
/// drones (<see cref="Drone"/>, by id) or its pet (<see cref="Pet"/>). On the ship itself <see cref="Order"/> tells which was fitted first: items come online in that order
/// (<see cref="Fitting"/>).
/// </summary>
public sealed class ItemFit
{
    public ShipId Ship { get; set; }
    /// <summary>The drone it is on (0: not on a drone).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Drone { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet { get; set; }
    /// <summary>When it was fitted, against the other items on the ship itself (0: on a drone or the pet, or saved before there was power and CPU).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Order { get; set; }

    [JsonIgnore]
    public bool OnShip => Drone == 0 && !Pet;

    public ItemFit Copy() => new() { Ship = Ship, Drone = Drone, Pet = Pet, Order = Order };
}
