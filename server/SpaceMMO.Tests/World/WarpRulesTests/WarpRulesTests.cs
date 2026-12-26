using SpaceMMO.Shared.World;

namespace SpaceMMO.Tests;

public class WarpRulesTests
{
    [Fact]
    public void A_ship_can_warp_anywhere_else_in_its_star_system()
    {
        foreach (var from in MapCatalog.All)
        foreach (var to in MapCatalog.All)
            Assert.Equal(from != to && StarSystemCatalog.Of(from.Id) == StarSystemCatalog.Of(to.Id), WarpRules.CanReach(from.Id, to.Id));
        Assert.False(WarpRules.CanReach(101, 999));
    }

    [Fact]
    public void The_menu_lists_every_map_of_the_system_once_planets_by_number()
    {
        foreach (var system in StarSystemCatalog.All)
        {
            var planets = WarpRules.Planets(system.ExitPlanet);
            Assert.Equal(planets.OrderBy(p => p.Id), planets);
            var listed = planets.Concat(planets.SelectMany(p => WarpRules.Moons(p.Id))).Select(m => m.Id).ToList();
            Assert.Equal(MapCatalog.All.Where(m => StarSystemCatalog.Of(m.Id) == system).Select(m => m.Id).Order(), listed.Order());
        }
        Assert.Equal(["1-6", "1-7", "1-8", "1-9", "1-10"], WarpRules.Planets(1091).Select(p => p.Name)); // from a moon too
    }

    [Fact]
    public void A_warp_comes_out_at_its_tower_and_a_passage_at_the_other_portal()
    {
        Assert.Equal(MapCatalog.Get(103).Tower(TowerSide.Right).Position, new WarpTarget(103, TowerSide.Right).Position);
        Assert.Equal(MapCatalog.Get(106).Portal!.Position, new WarpTarget(106, null).Position);
        Assert.True(WarpRules.PortalPrepareMs > WarpRules.ShelteredPrepareMs);
    }
}
