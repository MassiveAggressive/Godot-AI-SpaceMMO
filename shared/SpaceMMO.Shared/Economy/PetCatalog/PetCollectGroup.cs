namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What the collecting pet may pick up (bits of <see cref="OwnedPet.CollectGroups"/>), each in a tab of the pet window
/// (<see cref="PetCatalog.TabOf"/>). More groups come later.
/// </summary>
[Flags]
public enum PetCollectGroup : byte
{
    None = 0,
    /// <summary>The loot boxes creatures leave (raw materials).</summary>
    CreatureMaterials = 1,
    /// <summary>The crystals growing in ore fields (5-3), anyone's to take.</summary>
    Crystals = 2,
    All = CreatureMaterials | Crystals,
}
