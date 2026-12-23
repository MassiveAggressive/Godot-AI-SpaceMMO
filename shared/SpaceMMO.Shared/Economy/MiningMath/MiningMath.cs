using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Mining ore, small pieces and asteroids: a ship within <see cref="Range"/> of the one its pilot targets works on it with all its mining tools
/// (<see cref="ItemStats.IsMiningTool"/>, in weapon slots) in cycles, and what they break off goes into its hold at the
/// end of each. A tool does its whole yield on its own kind, half of it on the other: mining lasers are for ore, crystal
/// cutters for the pirates' crystals. Mining ships get far more out of every tool (<see cref="Gameplay.ShipStats.MiningBonus"/>):
/// slots alone do not make a warship a miner. Client and server compute with the same.
/// </summary>
public static class MiningMath
{
    /// <summary>The tools reach this far (m).</summary>
    public const float Range = 40f;
    /// <summary>How long (ms) a cycle takes without any skill.</summary>
    public const int BaseCycleMs = 4000;
    /// <summary>What a tool does of its yield on the other kind of asteroid.</summary>
    public const float OtherKindShare = 0.5f;

    /// <summary>Whether an asteroid of this material is of crystal (for crystal cutters) rather than ore.</summary>
    public static bool IsCrystal(MaterialType material) => MaterialCatalog.Get(material).Pirate;

    /// <summary>The mining tools that work on the active ship.</summary>
    public static IEnumerable<OwnedItem> Tools(HangarState state) =>
        state.ActiveItems.Where(item => ItemCatalog.Get(item.Type).IsMiningTool);

    public static int CycleMs(HangarState state) =>
        (int)MathF.Round(BaseCycleMs / (1f + SkillBonuses.Total(state.Skills, BonusKind.MiningSpeed, state.ActiveType)));

    /// <summary>Units one tool breaks off in a cycle, with the pilot's mastery of its model and its skills.</summary>
    public static float YieldOf(HangarState state, ItemType tool, MaterialType material)
    {
        var stats = ItemCatalog.Get(tool);
        if (!stats.IsMiningTool) return 0f;
        var crystal = IsCrystal(material);
        var kind = (stats.Category == ItemCategory.CrystalCutter) == crystal ? 1f : OtherKindShare;
        return stats.Yield * kind * Mastery.Factor(state.Skills, tool) * (1f + ShipCatalog.Get(state.ActiveType).MiningBonus)
               * (1f + SkillBonuses.Total(state.Skills, BonusKind.MiningYield, state.ActiveType)
                     + SkillBonuses.Total(state.Skills, crystal ? BonusKind.CrystalYield : BonusKind.RockYield, state.ActiveType));
    }

    /// <summary>Units all the ship's tools, or just <paramref name="tools"/>, break off in a cycle.</summary>
    public static float Yield(HangarState state, MaterialType material, IEnumerable<OwnedItem>? tools = null) => (tools ?? Tools(state)).Sum(tool => YieldOf(state, tool.Type, material));
}
