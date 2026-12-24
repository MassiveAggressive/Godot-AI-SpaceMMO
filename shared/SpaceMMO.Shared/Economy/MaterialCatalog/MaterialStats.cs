namespace SpaceMMO.Shared.Economy;

/// <summary>
/// A raw material: its name (a real element or substance), what a station pays for one in credits, what it
/// strengthens (<see cref="MaterialUse.None"/>: nothing) and, for a pirate material, the energy the outpost on 5-4
/// gives for one (it is then sold nowhere else).
/// </summary>
public sealed record MaterialStats(string Name, long SellPrice, MaterialUse Use, int Energy = 0)
{
    /// <summary>A pirate material: found only on the pirate maps, traded only for energy at the outpost.</summary>
    public bool Pirate => Energy > 0;

    /// <summary>Ore: only worth what a station pays for it.</summary>
    public bool Ore => Use == MaterialUse.None && !Pirate;
}
