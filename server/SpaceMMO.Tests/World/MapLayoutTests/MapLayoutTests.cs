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
        Assert.Equal(ShipCatalog.NpcKinds.Where(kind => !ShipCatalog.IsPirate(kind)).ToHashSet(), ubers);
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
    public void Ore_grows_only_on_5_3_clear_of_its_gates()
    {
        foreach (var map in MapCatalog.All)
        {
            var fields = MapLayout.OreFieldsFor(map);
            if (map.Id != MapCatalog.PirateFields)
            {
                Assert.Empty(fields);
                continue;
            }
            Assert.True(fields.Count >= 2);
            foreach (var field in fields)
            foreach (var gate in map.Gates)
                Assert.True(System.Numerics.Vector2.Distance(field.Center, gate.Position) - field.Radius > NpcBrain.GateKeepOut);
        }
    }

    [Fact]
    public void Every_map_has_bosses()
    {
        foreach (var map in MapCatalog.All.Where(m => m.Id != MapCatalog.UberMap))
            Assert.Contains(MapLayout.For(map), s => ShipCatalog.RankOf(s.Type) == ShipRank.Boss);
    }
}
