using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Tests;

public class StarSystemCatalogTests
{
    [Fact]
    public void Every_map_but_the_moons_is_a_planet_of_exactly_one_system_on_an_orbit_of_its_own()
    {
        Assert.Equal(8, StarSystemCatalog.All.Count);
        Assert.Equal(MapCatalog.All.Where(m => !m.IsMoon).Select(m => m.Id).Order(), StarSystemCatalog.All.SelectMany(s => s.Planets).Order());
        foreach (var system in StarSystemCatalog.All)
        {
            Assert.Equal(Enumerable.Range(1, system.Planets.Count), system.Planets.Select(system.OrbitOf));
            Assert.All(system.Planets, id => Assert.Equal(system.Owner, MapCatalog.Get(id).Owner));
        }
    }

    [Fact]
    public void Only_the_outermost_planet_leads_out_of_a_system()
    {
        foreach (var system in StarSystemCatalog.All)
        {
            var exits = system.Planets
                .Where(id => MapCatalog.Get(id).Gates.Any(gate => StarSystemCatalog.LeavesSystem(id, gate)));
            Assert.Equal([system.ExitPlanet], exits);
        }
    }

    [Fact]
    public void Stations_lie_on_the_innermost_orbit()
    {
        foreach (var system in StarSystemCatalog.All.Where(s => s != StarSystemCatalog.Crossing))
            Assert.Equal([system.Planets[0]], system.Planets.Where(id => MapCatalog.Get(id).HasStation));
        Assert.DoesNotContain(StarSystemCatalog.Crossing.Planets, id => MapCatalog.Get(id).HasStation);
    }

    [Fact]
    public void Systems_are_linked_as_designed()
    {
        static string[] Neighbours(string name)
        {
            var system = StarSystemCatalog.All.Single(s => s.Name == name);
            return MapCatalog.Get(system.ExitPlanet).Gates.Select(g => StarSystemCatalog.Of(g.TargetMapId))
                .Where(s => s != system).Select(s => s.Name).Order(StringComparer.Ordinal).ToArray();
        }

        Assert.Equal(["Halkyon"], Neighbours("Aurelia"));
        Assert.Equal(["Umbra"], Neighbours("Noktis"));
        Assert.Equal(["Kobalt"], Neighbours("Ferrum"));
        Assert.Equal(["Aurelia", "Kesişim"], Neighbours("Halkyon"));
        Assert.Equal(["Halkyon", "Kobalt", "Kızıl Pus", "Umbra"], Neighbours("Kesişim"));
        Assert.Equal(["Kesişim"], Neighbours("Kızıl Pus"));
        Assert.Equal(Faction.Helion, StarSystemCatalog.Of(MapCatalog.HomeOf(Faction.Helion)).Owner);
    }
}
