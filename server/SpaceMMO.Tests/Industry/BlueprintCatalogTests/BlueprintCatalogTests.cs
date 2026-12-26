using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;
using static SpaceMMO.Shared.Industry.PartType;

namespace SpaceMMO.Tests;

public class BlueprintCatalogTests
{
    /// <summary>What a pilot builds one run for (of many): the materials the refinery takes, waste included, and the fee.</summary>
    private static double CostOf(Product product, int materialLevel = 0, int yieldPercent = RefineCatalog.BaseYieldPercent) =>
        BlueprintCatalog.ValueOf(BlueprintCatalog.Cost(product, 100, materialLevel)) / 100.0 * (100.0 / yieldPercent + IndustryRules.FeePercent / 100.0);

    [Fact]
    public void Building_is_cheaper_than_the_shop_but_never_pays_by_selling_or_losing_it()
    {
        foreach (var product in BlueprintCatalog.All)
        {
            var share = CostOf(product) / BlueprintCatalog.ShopPrice(product);
            Assert.True(share < 1, $"{product} costs {share:P0} of the shop price");
            var back = product.Kind switch // the best a sale, or for a ship the insurance, pays
            {
                ProductKind.Ammo => 0,
                ProductKind.Ship => Insurance.BasicShare,
                _ => HangarRules.DroneSellShare,
            };
            Assert.True(share > back, $"{product} costs {share:P0}, pays back {back:P0}");
            Assert.True(back >= HangarRules.DroneSellShare || product.Kind == ProductKind.Ammo);

            // With everything researched and learned it still costs more than a sale brings, and than what the insurance pays
            // beyond the first credits; those come down when the shop does (docs/URETIM-SISTEMI.md, step 3).
            var best = CostOf(product, ResearchCatalog.MaxLevel, IndustryRules.YieldPercent(Hangars.Veteran())) / BlueprintCatalog.ShopPrice(product);
            Assert.True(product.Kind == ProductKind.Ammo || best > HangarRules.DroneSellShare, $"{product} costs {best:P0} at best");
        }
    }

    [Fact]
    public void The_first_tiers_take_no_parts_from_the_dangerous_maps()
    {
        foreach (var product in BlueprintCatalog.All.Where(product => BlueprintCatalog.Get(product).Tier <= 1))
            Assert.All(BlueprintCatalog.Get(product).Parts, part => Assert.True(part.Part is HullPlate or CableLoom or PowerCell, $"{product}"));
    }

    [Fact]
    public void Every_credit_item_ship_drone_and_ammunition_can_be_built_and_every_level_opens_something()
    {
        foreach (var type in ItemCatalog.All)
            Assert.Equal(ItemCatalog.Get(type).Currency == Currency.Credits, BlueprintCatalog.IsKnown(type));
        foreach (var type in AmmoCatalog.All) Assert.True(BlueprintCatalog.IsKnown(type));
        foreach (var type in DroneCatalog.All) Assert.True(BlueprintCatalog.IsKnown(type));
        foreach (var type in Shared.Gameplay.ShipCatalog.PlayerShips)
            Assert.Equal(type != Shared.Gameplay.ShipType.Starter, BlueprintCatalog.IsKnown(type)); // that one is always given
        for (var level = 1; level <= SkillCatalog.MaxLevel; level++) Assert.NotEmpty(Requirements.Unlocks(SkillType.Production, level));
    }

    [Fact]
    public void A_product_survives_going_as_one_number()
    {
        foreach (var product in BlueprintCatalog.All) Assert.Equal(product, Product.FromId(product.ToId()));
        Assert.Equal(BlueprintCatalog.All.Count, BlueprintCatalog.All.Select(product => product.ToId()).Distinct().Count());
        foreach (var id in new[] { 0, -5, 1, int.MinValue, int.MaxValue, 257_001 }) Assert.False(BlueprintCatalog.IsKnown(Product.FromId(id)));
    }
}
