namespace SpaceMMO.Client.UI;

/// <summary>The groups the quick bar's open palette shows its actions in, each only while the ship or the pilot has what it is for.</summary>
public enum QuickCategory
{
    LaserAmmo,
    Rockets,
    /// <summary>The weapons fitted to the ship, one by one, and the groups the player made of them.</summary>
    Weapons,
    /// <summary>The ship's mining tools, which work together.</summary>
    Mining,
    /// <summary>Ammunition purchases the player added from the shop.</summary>
    QuickBuy,
    /// <summary>The pet: launch or call back, and its modules (shown while the ship has a pet).</summary>
    Pet,
    /// <summary>Drone formations: shown once the pilot has bought one (then with the default one too), while the ship has drones.</summary>
    Formations,
}
