using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Shared.Industry;

/// <summary>
/// The blueprint copies bosses, ubers and pirates leave in their boxes now and then, to be balanced here: the farther out the map, the
/// better what can be built with them. Only of products whose line is open to the pilot; ammunition and the pet never drop.
/// </summary>
public static class BlueprintDrops
{
    /// <summary>The chance (percent) that a creature leaves one (0: never).</summary>
    public static int Chance(ShipType creature) => ShipCatalog.RankOf(creature) switch
    {
        ShipRank.Uber => 50,
        ShipRank.Boss => 15,
        _ => ShipCatalog.PirateKinds.Contains(creature) ? 4 : 0,
    };

    /// <summary>The best production level of what drops on a map of a tier (1..10); one below it drops too.</summary>
    public static int TopTier(int mapTier) => Math.Clamp((mapTier + 1) / 2, 1, SkillCatalog.MaxLevel);

    /// <summary>What <paramref name="creature"/> leaves for a pilot on a map of <paramref name="mapTier"/> (null: nothing).</summary>
    public static (Product Product, int Runs)? Roll(ShipType creature, int mapTier, SkillState skills, Random random)
    {
        var chance = Chance(creature);
        if (chance == 0 || random.Next(100) >= chance) return null;
        var top = TopTier(mapTier);
        var possible = BlueprintCatalog.All.Where(product => Weight(product) > 0
            && BlueprintCatalog.Get(product).Tier is var tier && tier <= top && tier >= top - 1
            && BlueprintCatalog.LineOpen(skills, product)).ToList();
        if (possible.Count == 0) return null;
        var roll = random.Next(possible.Sum(Weight));
        foreach (var product in possible)
        {
            roll -= Weight(product);
            if (roll < 0) return (product, random.Next(1, MostRuns(product) + 1));
        }
        return null;
    }

    /// <summary>How often a product comes compared with the others.</summary>
    private static int Weight(Product product) => product.Kind switch
    {
        ProductKind.Item => 4,
        ProductKind.Drone => 2,
        ProductKind.Ship => 1,
        _ => 0,
    };

    private static int MostRuns(Product product) => product.Kind switch
    {
        ProductKind.Item => ResearchCatalog.MaxCopyRuns,
        ProductKind.Drone => 3,
        _ => 1,
    };
}
