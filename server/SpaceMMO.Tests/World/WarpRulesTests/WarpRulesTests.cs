using System.Numerics;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Tests;

public class WarpRulesTests
{
    [Fact]
    public void A_ship_can_warp_anywhere_in_its_star_system_and_nowhere_else()
    {
        foreach (var from in MapCatalog.All)
        foreach (var to in MapCatalog.All)
            Assert.Equal(StarSystemCatalog.Of(from.Id) == StarSystemCatalog.Of(to.Id), WarpRules.CanReach(from.Id, to.Id));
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

    [Theory]
    [InlineData(101, 105, 7000)]
    [InlineData(105, 101, 7000)]
    [InlineData(101, 1011, 3000)] // its own moon
    [InlineData(1011, 1012, 3000)]
    [InlineData(1011, 103, 5000)]
    [InlineData(101, 101, 3000)] // the other tower
    public void The_way_takes_longer_the_more_orbits_lie_between(int from, int to, int ms) =>
        Assert.Equal(ms, WarpRules.TravelTimeMs(from, to));

    [Fact]
    public void Choosing_a_planet_means_its_left_tower_or_where_the_ship_is_the_farther_one()
    {
        var home = MapCatalog.Default;
        var other = MapCatalog.Get(103);
        Assert.Equal(TowerSide.Left, WarpRules.DefaultTower(other, home.Id, home.Towers[0].Position).Side);
        Assert.Equal(TowerSide.Right, WarpRules.DefaultTower(home, home.Id, home.Towers[0].Position).Side);
        Assert.Equal(TowerSide.Left, WarpRules.DefaultTower(home, home.Id, home.Towers[1].Position + new Vector2(-300, 0)).Side);
    }
}
