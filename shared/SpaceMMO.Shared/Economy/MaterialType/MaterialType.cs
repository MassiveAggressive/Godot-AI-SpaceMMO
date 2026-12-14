namespace SpaceMMO.Shared.Economy;

/// <summary>Raw materials NPCs leave behind. Values are part of the protocol and of saved hangars: never renumber.</summary>
public enum MaterialType : byte
{
    /// <summary>Strengthens laser shots.</summary>
    Lumen = 1,
    /// <summary>Strengthens rockets.</summary>
    Pyrox = 2,
    /// <summary>Strengthens the shield generators for a while.</summary>
    Aegit = 3,
    /// <summary>Strengthens the speed generators for a while.</summary>
    Velox = 4,
}
