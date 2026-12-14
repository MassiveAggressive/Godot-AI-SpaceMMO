namespace SpaceMMO.Shared.Economy;

/// <summary>What the collecting pet may pick up (bits of <see cref="OwnedPet.CollectGroups"/>). More groups come later.</summary>
[Flags]
public enum PetCollectGroup : byte
{
    None = 0,
    /// <summary>The loot boxes creatures leave (raw materials).</summary>
    CreatureMaterials = 1,
}
