namespace SpaceMMO.Shared.Economy;

/// <summary>An ore: its name, the energy the outpost pays for one, and how often it lies in a field (a weight).</summary>
public sealed record OreStats(string Name, int Energy, int Weight);
