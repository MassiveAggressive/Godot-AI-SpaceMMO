namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Ore crystals that lie in the ore fields of map 5-3, one unit each, for anyone to pick up. Values are part of the
/// protocol and of saved hangars: never renumber.
/// </summary>
public enum OreType : byte
{
    Quartz = 1,
    Amethyst = 2,
    Plasmite = 3,
}
