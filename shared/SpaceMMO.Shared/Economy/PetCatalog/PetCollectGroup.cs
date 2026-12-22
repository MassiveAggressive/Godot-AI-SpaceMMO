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
    // 2 was the crystals in ore fields (they are only mined now): gone, never reused.
    All = CreatureMaterials,
}
