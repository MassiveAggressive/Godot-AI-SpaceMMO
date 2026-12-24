using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// The station depot (<see cref="HangarState.Depot"/>, without a limit, the same one at both bases) and the refinery,
/// which turns materials in the depot into parts at once. All of it works only at a base station; that the ship is at one
/// is the server's check.
/// </summary>
public static class IndustryRules
{
    /// <summary>
    /// Puts <paramref name="count"/> units (0: all) of a material (<paramref name="type"/> 0: of every one) from the holds
    /// into the depot. The ship's units go first, then the pet's.
    /// </summary>
    public static HangarResult Store(HangarState state, MaterialType type, int count)
    {
        if (type != 0 && !MaterialCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count < 0) return HangarError.InvalidCount;
        var types = type == 0 ? HangarRules.HeldMaterials(state).ToList() : [type];
        var stored = false;
        foreach (var material in types)
        {
            var units = state.AllMaterialCount(material);
            if (type != 0 && count > 0) units = Math.Min(units, count);
            units = Math.Min(units, int.MaxValue - state.DepotCount(material));
            if (units <= 0) continue;
            var left = HangarRules.Take(state.Materials, material, units);
            if (left > 0 && state is { PetAboard: true, Pet: { } pet }) HangarRules.Take(pet.Materials, material, left);
            state.Depot[material] = state.DepotCount(material) + units;
            stored = true;
        }
        return stored ? HangarError.None : HangarError.NotOwned;
    }

    /// <summary>Takes <paramref name="count"/> units (0: all) of a material out of the depot, as many as the ship's hold has room for.</summary>
    public static HangarResult Withdraw(HangarState state, MaterialType type, int count)
    {
        if (!MaterialCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count < 0) return HangarError.InvalidCount;
        var held = state.DepotCount(type);
        if (held <= 0) return HangarError.NotOwned;
        if (state.CargoRoom <= 0) return HangarError.HoldFull;
        var units = Math.Min(count == 0 ? held : Math.Min(count, held), state.CargoRoom);
        HangarRules.Take(state.Depot, type, units);
        state.Materials[type] = state.MaterialCount(type) + units;
        return HangarError.None;
    }

    /// <summary>Makes <paramref name="count"/> of a part from the materials in the depot: all of them or none.</summary>
    public static HangarResult Refine(HangarState state, PartType type, int count)
    {
        if (!RefineCatalog.IsKnown(type)) return HangarError.UnknownItem;
        if (count <= 0 || count > int.MaxValue - state.PartCount(type)) return HangarError.InvalidCount;
        if (count > RefineCatalog.MaxParts(type, state.Depot)) return HangarError.NotEnoughMaterials;
        foreach (var (material, units) in RefineCatalog.Cost(type, count)) HangarRules.Take(state.Depot, material, (int)units);
        state.Parts[type] = state.PartCount(type) + count;
        return HangarError.None;
    }
}
