using System.Text.Json.Serialization;

namespace SpaceMMO.Shared.Economy;

/// <summary>A drone a pilot owns. <see cref="Id"/> comes from the same counter as item ids.</summary>
public sealed class OwnedDrone
{
    public int Id { get; set; }
    public DroneType Type { get; set; }
    /// <summary>Where it is kept while it is with no ship (<see cref="OwnedShip.Drones"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Place At { get; set; }
}
