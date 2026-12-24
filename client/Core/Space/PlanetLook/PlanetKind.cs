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
    /// <summary>Dust, canyons, old craters and small ice caps.</summary>
    Desert = 3,
    /// <summary>Black rock and lava, from thin cracks to whole seas of it.</summary>
    Volcanic = 4,
    /// <summary>A frozen ocean, crossed by long cracks.</summary>
    Ice = 5,
    /// <summary>A single city around the whole planet.</summary>
    City = 6,
    /// <summary>Brown rock torn by deep rifts (the hunting moons).</summary>
    Rifted = 7,
    /// <summary>Rock overgrown with crystals (the pirates' mining moons).</summary>
    Crystal = 8,
}
