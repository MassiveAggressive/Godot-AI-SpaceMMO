using System.Text.Json.Serialization;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Where an item sits, in one configuration, while <see cref="Ship"/> flies: on the ship itself, on one of the
/// drones (<see cref="Drone"/>, by id) or on the pet (<see cref="Pet"/>). Every ship has its own layout, drones and
/// pet included.
/// </summary>
public sealed class ItemFit
{
    public ShipType Ship { get; set; }
    /// <summary>The drone it is on (0: not on a drone).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Drone { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pet { get; set; }

    [JsonIgnore]
    public bool OnShip => Drone == 0 && !Pet;

    public ItemFit Copy() => new() { Ship = Ship, Drone = Drone, Pet = Pet };
}
