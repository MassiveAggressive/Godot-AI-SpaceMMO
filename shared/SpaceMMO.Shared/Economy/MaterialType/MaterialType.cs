namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Raw materials. Values are part of the protocol, and names are the keys of saved hangars: never renumber or rename
/// one (the names players see are in <see cref="MaterialCatalog"/>).
/// </summary>
public enum MaterialType : byte
{
    /// <summary>Neon: strengthens laser shots.</summary>
    Lumen = 1,
    /// <summary>Hydrazine: strengthens rockets.</summary>
    Pyrox = 2,
    /// <summary>Titanium: strengthens the shield for a while.</summary>
    Aegit = 3,
    /// <summary>Xenon: strengthens the speed for a while.</summary>
    Velox = 4,

    // Pirate materials: only on the pirate maps, traded for energy at the outpost on 5-4.
    /// <summary>Quartz crystals of 5-5's ore fields.</summary>
    Quartz = 5,
    /// <summary>Amethyst crystals of 5-5's ore fields.</summary>
    Amethyst = 6,
    /// <summary>Iridium crystals of 5-5's ore fields (rare).</summary>
    Iridium = 7,
    /// <summary>Helium-3, left by pirates.</summary>
    Helium3 = 8,
    /// <summary>Tritium, left by pirates (rarer).</summary>
    Tritium = 9,

    // Ore: strengthens nothing, sold at any station. Ordinary on the factions' maps, precious on the shared ones.
    Iron = 10,
    Copper = 11,
    Nickel = 12,
    Gold = 13,
    Platinum = 14,
    /// <summary>Only in the rich fields that turn up at random on the shared maps.</summary>
    Rhodium = 15,
}
