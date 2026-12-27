namespace SpaceMMO.Shared.Economy;

/// <summary>A drone kind: how many lasers it carries, its price, and the units of a hold it takes while it is with no ship.</summary>
public sealed record DroneStats(string Name, int Slots, long Price, int Volume);
