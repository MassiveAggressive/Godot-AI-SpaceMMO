namespace SpaceMMO.Shared.Economy;

/// <summary>
/// The pilot's pet (<see cref="PetCatalog"/>): the modules bought and fitted, the module in use, what it
/// collects and whether it is out in space (kept across jumps and logins). Items on it are marked on the items
/// themselves (<see cref="ItemFit.Pet"/>, per ship).
/// </summary>
public sealed class OwnedPet
{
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

    /// <summary>Takes modules out that are not owned or for which a pet of <paramref name="level"/> has no slot.</summary>
    internal void TrimModules(int level)
    {
        Fitted = Fitted.Where(Modules.Contains).Distinct().Take(PetCatalog.ModuleSlots(level)).ToList();
        if (ActiveModule != PetModule.None && !Fitted.Contains(ActiveModule)) ActiveModule = PetModule.None;
    }
}
