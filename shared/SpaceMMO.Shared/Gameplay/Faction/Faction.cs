namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// The three factions a pilot can join. Values are stored in the database and sent over the network: never reuse
/// or renumber one. Names and descriptions are in <see cref="Factions"/>.
/// </summary>
public enum Faction : byte
{
    Helion = 1,
    Vanta = 2,
    Kestrel = 3,
}
