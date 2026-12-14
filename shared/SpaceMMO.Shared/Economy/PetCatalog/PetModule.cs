namespace SpaceMMO.Shared.Economy;

/// <summary>What a pet does while out (<see cref="PetCatalog"/>). Values are part of the protocol and of saved hangars.</summary>
public enum PetModule : byte
{
    /// <summary>No module chosen: the pet only follows the ship.</summary>
    None = 0,
    /// <summary>Fights with the pilot: its target first, otherwise whoever attacks the pilot.</summary>
    Defense = 1,
    /// <summary>Collects the pilot's loot boxes of the chosen groups (<see cref="PetCollectGroup"/>).</summary>
    Collect = 2,
    /// <summary>Flies at the pilot's target and blows up (then needs <see cref="PetCatalog.RelaunchDelayMs"/>).</summary>
    Kamikaze = 3,
}
