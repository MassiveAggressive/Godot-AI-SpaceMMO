namespace SpaceMMO.Shared.Economy;

/// <summary>A raw material: its name, what a station pays for one, and what it strengthens.</summary>
public sealed record MaterialStats(string Name, long SellPrice, MaterialUse Use);
