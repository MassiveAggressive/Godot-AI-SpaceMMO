using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.EconomySim;

/// <summary>
/// What building every product costs a beginner and a master (all skills, the blueprint fully researched) beside the shop, the sale and
/// the insurance, and what it teaches. Nothing is simulated: all of it follows from the catalogs.
/// </summary>
internal static class IndustryTable
{
    public static IEnumerable<string> Lines()
    {
        yield return "product;tier;minutes;shop;blueprint;cost;cost_master;sale;insurance;xp;titanium;neon";
        foreach (var product in BlueprintCatalog.All)
        {
            var recipe = BlueprintCatalog.Get(product);
            var sale = product.Kind switch
            {
                ProductKind.Item => BlueprintCatalog.ShopPrice(product) / 2,
                ProductKind.Drone => HangarRules.SellPrice((DroneType)product.Type),
                _ => 0,
            };
            var worth = BlueprintCatalog.ValueOf(BlueprintCatalog.Cost(product, 1));
            yield return FormattableString.Invariant($"{BlueprintCatalog.Name(product)};{recipe.Tier};{recipe.Minutes};{BlueprintCatalog.ShopPrice(product)};{BlueprintCatalog.Price(product)};")
                + FormattableString.Invariant($"{Cost(product, 0, 0)};{Cost(product, SkillCatalog.MaxLevel, ResearchCatalog.MaxLevel)};{sale};")
                + FormattableString.Invariant($"{(product.Kind == ProductKind.Ship ? Insurance.For((ShipType)product.Type) : 0)};{worth * IndustryRules.XpPerCredit:0.#};")
                + $"{Units(product, MaterialType.Aegit)};{Units(product, MaterialType.Lumen)}";
        }
    }

    private static int Yield(int refining) =>
        RefineCatalog.BaseYieldPercent + refining * SkillBonuses.Of(SkillType.Refining).Single(bonus => bonus.Kind == BonusKind.RefineYield).Percent;

    /// <summary>What the materials would have sold for, with the waste, and the fee.</summary>
    private static long Cost(Product product, int refining, int research)
    {
        var parts = BlueprintCatalog.Cost(product, 1, research).ToList();
        return parts.Sum(part => RefineCatalog.Cost(part.Part, part.Count, Yield(refining)).Sum(input => input.Units * MaterialCatalog.Get(input.Material).SellPrice))
               + IndustryRules.Fee(product, 1, research);
    }

    /// <summary>The units of a material a beginner needs for one.</summary>
    private static long Units(Product product, MaterialType material) => BlueprintCatalog.Cost(product, 1)
        .Sum(part => RefineCatalog.Cost(part.Part, part.Count, Yield(0)).Where(input => input.Material == material).Sum(input => input.Units));
}
