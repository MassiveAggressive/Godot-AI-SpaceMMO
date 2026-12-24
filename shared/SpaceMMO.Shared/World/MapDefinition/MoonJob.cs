namespace SpaceMMO.Shared.World;

/// <summary>What a moon map is for (<see cref="MapContents"/>).</summary>
public enum MoonJob : byte
{
    /// <summary>Not a moon.</summary>
    None = 0,
    /// <summary>Ore (crystals on the pirates' moons) and few NPCs.</summary>
    Mining = 1,
    /// <summary>Its planet's NPCs in a much smaller space, and no ore.</summary>
    Hunting = 2,
}
