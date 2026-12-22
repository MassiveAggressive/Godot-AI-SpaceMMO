using System.Numerics;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Economy;

/// <summary>
/// Mining ore, small pieces and asteroids: a ship within <see cref="Range"/> of the one it was sent to works on it with all its mining tools
/// (<see cref="ItemStats.IsMiningTool"/>, in weapon slots) in cycles, and what they break off goes into its hold at the
/// end of each. A tool does its whole yield on its own kind, half of it on the other: mining lasers are for ore, crystal
/// cutters for the pirates' crystals. Client and server compute with the same.
/// </summary>
public static class MiningMath
{
    /// <summary>The tools reach this far (m).</summary>
    public const float Range = 40f;
    /// <summary>A ship sent to an asteroid stops at this share of the range from it.</summary>
    private const float StopAt = 0.7f;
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
        (int)MathF.Round(BaseCycleMs / (1f + SkillBonuses.Total(state.Skills, BonusKind.MiningSpeed, state.ActiveShip)));

    /// <summary>Units one tool breaks off in a cycle, with the pilot's mastery of its model and its skills.</summary>
    public static float YieldOf(HangarState state, ItemType tool, MaterialType material)
    {
        var stats = ItemCatalog.Get(tool);
        if (!stats.IsMiningTool) return 0f;
        var crystal = IsCrystal(material);
        var kind = (stats.Category == ItemCategory.CrystalCutter) == crystal ? 1f : OtherKindShare;
        return stats.Yield * kind * Mastery.Factor(state.Skills, tool)
               * (1f + SkillBonuses.Total(state.Skills, BonusKind.MiningYield, state.ActiveShip)
                     + SkillBonuses.Total(state.Skills, crystal ? BonusKind.CrystalYield : BonusKind.RockYield, state.ActiveShip));
    }

    /// <summary>Units all the ship's tools break off in a cycle.</summary>
    public static float Yield(HangarState state, MaterialType material) => Tools(state).Sum(tool => YieldOf(state, tool.Type, material));

    /// <summary>
    /// Where a ship at <paramref name="from"/>, on its way to <paramref name="to"/> (the same point: it stands still),
    /// goes to mine an asteroid at <paramref name="rock"/>. Null: its course is fine, it is close enough and stays so;
    /// one that only flies past stops where it is.
    /// </summary>
    public static Vector2? StandPoint(Vector2 from, Vector2 to, Vector2 rock)
    {
        var away = from - rock;
        var distance = away.Length();
        if (distance > Range * 0.95f) return rock + away / distance * Range * StopAt;
        return Vector2.Distance(to, rock) <= Range ? null : from;
    }
}
