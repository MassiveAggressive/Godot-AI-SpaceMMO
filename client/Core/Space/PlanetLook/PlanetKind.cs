namespace SpaceMMO.Client.Space;

/// <summary>What a planet's or moon's surface is made of; the numbers are the ones <c>Planet.gdshader</c> knows.</summary>
public enum PlanetKind
{
    /// <summary>Oceans, continents, ice caps and clouds.</summary>
    Earthlike = 0,
    /// <summary>Bare grey rock with craters (the mining moons).</summary>
    Cratered = 1,
    /// <summary>No ground, only clouds: bands torn by winds, and storms.</summary>
    GasGiant = 2,
}
