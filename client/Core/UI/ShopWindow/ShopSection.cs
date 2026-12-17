namespace SpaceMMO.Client.UI;

/// <summary>A list of the shop: what its sub-menu shows at the bottom of the window.</summary>
public enum ShopSection
{
    Ships,
    Drones,
    Lasers,
    RocketLaunchers,
    MultiLaunchers,
    MineLayers,
    Shields,
    SpeedGenerators,
    LaserAmmo,
    Rockets,
    /// <summary>Rockets of the multi rocket launcher.</summary>
    SalvoRockets,
    Mines,
    /// <summary>Drone formations (under the drones menu).</summary>
    Formations,
    /// <summary>The pet itself (bought once).</summary>
    Pet,
    /// <summary>Modules for the pet.</summary>
    PetModules,
    /// <summary>Extras for the ship's extra slots (the teleporter).</summary>
    Extras,
}
