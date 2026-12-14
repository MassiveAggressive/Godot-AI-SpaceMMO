namespace SpaceMMO.Client.UI;

/// <summary>The groups the quick bar's open palette shows its actions in. More come with extras.</summary>
public enum QuickCategory
{
    LaserAmmo,
    Rockets,
    /// <summary>Switches for the launchers' firing on their own while attacking.</summary>
    Automation,
    /// <summary>Ammunition purchases the player added from the shop.</summary>
    QuickBuy,
    /// <summary>The pet: launch or call back, and its modules (shown once the pilot has a pet).</summary>
    Pet,
    /// <summary>Drone formations: shown once the pilot has bought one (then with the default one too).</summary>
    Formations,
}
