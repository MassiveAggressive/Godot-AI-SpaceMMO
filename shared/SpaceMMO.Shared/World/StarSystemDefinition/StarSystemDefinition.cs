using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Shared.World;

/// <summary>
/// A star system: a star with a group of maps as its planets (docs/YILDIZ-SISTEMLERI.md).
/// </summary>
/// <param name="Name">Shown to players.</param>
/// <param name="Owner">The faction that rules it (null for the shared system and the pirates').</param>
/// <param name="Planets">The ids of its maps from the innermost orbit to the outermost, one planet to an orbit. Only
/// the outermost one has a portal to other systems.</param>
public sealed record StarSystemDefinition(string Name, Faction? Owner, IReadOnlyList<int> Planets)
{
    /// <summary>The planet on the outermost orbit, the only way in and out.</summary>
    public int ExitPlanet => Planets[^1];

    /// <summary>The planet's orbit, 1 the innermost; 0 if it is not in this system.</summary>
    public int OrbitOf(int mapId)
    {
        for (var i = 0; i < Planets.Count; i++)
            if (Planets[i] == mapId) return i + 1;
        return 0;
    }
}
