namespace SpaceMMO.Shared.Economy;

/// <summary>A drone kind: how many lasers or shield generators it carries, and its price.</summary>
public sealed record DroneStats(string Name, int Slots, long Price);
