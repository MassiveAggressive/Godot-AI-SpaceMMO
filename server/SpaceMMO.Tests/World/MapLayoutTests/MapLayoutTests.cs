using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapLayoutTests
{
    [Fact]
    public void Ubers_live_only_on_4_5_and_all_of_them_are_there()
    {
        foreach (var map in MapCatalog.All)
        {
            var ranks = MapLayout.For(map).Select(s => ShipCatalog.RankOf(s.Type)).ToList();
            if (map.Id == MapCatalog.UberMap) Assert.All(ranks, rank => Assert.Equal(ShipRank.Uber, rank));
            else Assert.DoesNotContain(ShipRank.Uber, ranks);
        }
        var ubers = MapLayout.For(MapCatalog.Get(MapCatalog.UberMap)).Select(s => ShipCatalog.KindOf(s.Type)).ToHashSet();
        Assert.Equal(ShipCatalog.NpcKinds.ToHashSet(), ubers);
    }

    [Fact]
    public void Pirates_live_only_on_the_pirate_maps_and_alone_there()
    {
        foreach (var map in MapCatalog.All)
        {
            var spawners = MapLayout.For(map);
            Assert.NotEmpty(spawners);
            Assert.All(spawners, s => Assert.Equal(map.Pirate, ShipCatalog.IsPirate(s.Type)));
        }
    }

    [Fact]
    public void Ore_grows_clear_of_the_gates_and_the_station()
    {
        foreach (var map in MapCatalog.All)
        {
            var fields = MapLayout.OreFieldsFor(map);
            Assert.Equal(map.MoonJob switch
            {
                MoonJob.Mining => false,
                MoonJob.Hunting => true,
                _ => map.Pirate && map.Id != MapCatalog.PirateFields,
            }, fields.Count == 0);
            foreach (var field in fields)
            {
                Assert.All(map.Shelters, shelter => Assert.True(
                    System.Numerics.Vector2.Distance(field.Center, shelter) - field.Radius > NpcBrain.ShelterKeepOut, map.Name));
                if (map.HasStation)
                    Assert.True(System.Numerics.Vector2.Distance(field.Center, map.StationPosition) - field.Radius > WorldConfig.StationRadius);
            }
        }
    }

    [Fact]
    public void Every_map_has_bosses()
    {
        foreach (var map in MapCatalog.All.Where(m => m.Id != MapCatalog.UberMap && !m.Pirate && m.MoonJob != MoonJob.Mining))
            Assert.Contains(MapLayout.For(map), s => ShipCatalog.RankOf(s.Type) == ShipRank.Boss);
    }
}
