using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapLayoutTests
{
    [Fact]
    public void Ubers_live_only_on_4_2_and_all_of_them_are_there()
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
    public void Every_map_has_bosses()
    {
        foreach (var map in MapCatalog.All.Where(m => m.Id != MapCatalog.UberMap))
            Assert.Contains(MapLayout.For(map), s => ShipCatalog.RankOf(s.Type) == ShipRank.Boss);
    }
}
