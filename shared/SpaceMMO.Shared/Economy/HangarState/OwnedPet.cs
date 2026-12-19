namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The pilot's pet (<see cref="PetCatalog"/>): its level, the modules bought and fitted, the module in use, what it
/// collects and whether it is out in space (kept across jumps and logins). Items on it are marked on the items
/// themselves (<see cref="OwnedItem.Pet1"/>, <see cref="OwnedItem.Pet2"/>).
/// </summary>
public sealed class OwnedPet
{
    public int Level { get; set; }
    /// <summary>Modules bought.</summary>
    public List<PetModule> Modules { get; set; } = [];
    /// <summary>Modules in its module slots (<see cref="PetCatalog.ModuleSlots"/>); only these can be used.</summary>
    public List<PetModule> Fitted { get; set; } = [];
    public PetModule ActiveModule { get; set; }
    public PetCollectGroup CollectGroups { get; set; } = PetCollectGroup.All;
    /// <summary>Launched: flies with the ship (again after a jump or a login).</summary>
    public bool Out { get; set; }
    /// <summary>The pet's own hold (at most <see cref="PetCatalog.Cargo"/> units): what it collects goes here.</summary>
    public Dictionary<MaterialType, int> Materials { get; set; } = new();
}
