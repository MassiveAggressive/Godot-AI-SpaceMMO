using System.Text.Json.Serialization;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// One of the pilot's pets (<see cref="PetCatalog"/>): its modules, the one in use, what it collects, its hold and whether
/// it is out in space (kept across jumps and logins). It flies with the ships it is put with (<see cref="OwnedShip.Pet"/>).
/// Its lasers belong to the ship's layout (<see cref="ItemFit.Pet"/>): another pet put with the ship takes them over.
/// </summary>
public sealed class OwnedPet
{
    /// <summary>From the same counter as item ids.</summary>
    public int Id { get; set; }
    /// <summary>Where it is kept, with what it holds, while it is with no ship.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Place At { get; set; }
    /// <summary>
    /// Modules in its module slots (<see cref="PetCatalog.ModuleSlots"/>), each kind once. Those in no pet are in
    /// a <see cref="Store"/>.
    /// </summary>
    public List<PetModule> Fitted { get; set; } = [];
    public PetModule ActiveModule { get; set; }
    public PetCollectGroup CollectGroups { get; set; } = PetCollectGroup.All;
    /// <summary>Launched: flies with the ship (again after a jump or a login).</summary>
    public bool Out { get; set; }
    /// <summary>The pet's own hold (at most <see cref="PetCatalog.Cargo"/> units): what it collects goes here.</summary>
    public Dictionary<MaterialType, int> Materials { get; set; } = new();

    /// <summary>Only in hangars saved when there was one pet: the modules bought for it, fitted or not (<see cref="HangarState.Normalize"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PetModule>? Modules { get; set; }
}
