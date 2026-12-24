using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Tests;

public class BlueprintDropsTests
{
    private static List<(Product Product, int Runs)> Roll(ShipType creature, int mapTier, SkillState skills, int times)
    {
        var random = new Random(11);
        return Enumerable.Range(0, times).Select(_ => BlueprintDrops.Roll(creature, mapTier, skills, random)).OfType<(Product, int)>().ToList();
    }

    [Fact]
    public void Only_bosses_ubers_and_pirates_leave_copies_the_ubers_most_often()
    {
        var skills = Hangars.Veteran().Skills;
        Assert.Empty(Roll(ShipType.Ikarus, 10, skills, 2000));
        Assert.Empty(Roll(ShipType.Korybant, 10, skills, 2000));
        var (boss, uber, pirate) = (Roll(ShipType.BossIkarus, 1, skills, 2000).Count, Roll(ShipType.UberIkarus, 10, skills, 2000).Count,
            Roll(ShipType.Korsar, 10, skills, 2000).Count);
        Assert.InRange(boss, 240, 360);
        Assert.InRange(uber, 900, 1100);
        Assert.InRange(pirate, 45, 120);
    }

    [Fact]
    public void Farther_maps_leave_better_ones_with_one_to_ten_runs()
    {
        var skills = Hangars.Veteran().Skills;
        for (var tier = 1; tier <= 10; tier++)
        {
            var top = BlueprintDrops.TopTier(tier);
            var drops = Roll(ShipType.UberIkarus, tier, skills, 1000);
            Assert.All(drops, drop =>
            {
                Assert.InRange(BlueprintCatalog.Get(drop.Product).Tier, top - 1, top);
                Assert.InRange(drop.Runs, 1, 10);
                Assert.False(drop.Product.Kind is ProductKind.Ammo or ProductKind.Pet);
            });
            Assert.Contains(drops, drop => BlueprintCatalog.Get(drop.Product).Tier == top);
        }
        Assert.Equal((1, 5), (BlueprintDrops.TopTier(1), BlueprintDrops.TopTier(10)));
    }

    [Fact]
    public void Nothing_of_a_closed_line_drops()
    {
        var drops = Roll(ShipType.UberIkarus, 5, HangarState.CreateStarter().Skills, 1000);
        Assert.NotEmpty(drops);
        Assert.All(drops, drop => Assert.True(drop.Product.Kind == ProductKind.Ship
            || ItemCatalog.Get((ItemType)drop.Product.Type) is { IsLaser: true, IsMiningTool: false }, drop.Product.ToString()));
    }
}
