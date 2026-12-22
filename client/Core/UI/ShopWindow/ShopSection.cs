namespace SpaceMMO.Client.UI;

/// <summary>A list of the shop: what its sub-menu shows at the bottom of the window.</summary>
public enum ShopSection
{
    Ships,
    Drones,
    Lasers,
    RocketLaunchers,
    LaserAmmo,
    Rockets,
    /// <summary>Drone formations (under the drones menu).</summary>
    Formations,
    /// <summary>The pet itself (bought once).</summary>
    Pet,
    /// <summary>Modules for the pet.</summary>
    PetModules,
    /// <summary>Mining tools (under the weapons menu: they go into weapon slots).</summary>
    MiningTools,
}
