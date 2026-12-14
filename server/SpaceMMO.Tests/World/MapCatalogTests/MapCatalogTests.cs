using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Tests;

public class MapCatalogTests
{
    [Fact]
    public void Map_and_gate_ids_are_unique()
    {
        Assert.Equal(MapCatalog.All.Count, MapCatalog.All.Select(m => m.Id).Distinct().Count());
        var gates = MapCatalog.All.SelectMany(m => m.Gates).ToList();
        Assert.Equal(gates.Count, gates.Select(g => g.Id).Distinct().Count());
    }

    [Fact]
    public void Every_gate_leads_to_a_gate_that_leads_back()
    {
        foreach (var map in MapCatalog.All)
        foreach (var gate in map.Gates)
        {
            var target = MapCatalog.Get(gate.TargetMapId);
            var back = target.FindGate(gate.TargetGateId);
            Assert.NotNull(back);
            Assert.Equal(map.Id, back.TargetMapId);
            Assert.Equal(gate.Id, back.TargetGateId);
            Assert.Equal(gate.Position, WorldConfig.ClampToMap(gate.Position)); // on the map
        }
    }

    [Fact]
    public void Arrival_is_in_the_middle_of_the_gate_on_the_target_map()
    {
        foreach (var gate in MapCatalog.All.SelectMany(m => m.Gates))
        {
            var (mapId, position) = MapCatalog.Arrival(gate);
            var exit = MapCatalog.Get(mapId).FindGate(gate.TargetGateId)!;
            Assert.Equal(gate.TargetMapId, mapId);
            Assert.Equal(exit.Position, position);
        }
    }

    [Fact]
    public void Every_faction_has_eight_maps_with_bases_on_the_first_and_the_last()
    {
        Assert.Equal(27, MapCatalog.All.Count);
        foreach (var faction in Factions.All)
        {
            var region = MapCatalog.RegionOf(faction);
            for (var number = 1; number <= 8; number++)
            {
                var map = MapCatalog.Get(MapCatalog.IdOf(region, number));
                Assert.Equal($"{region}-{number}", map.Name);
                Assert.Equal(faction, map.Owner);
                Assert.Equal(number, map.Tier);
                Assert.Equal(number is 1 or 8, map.HasStation);
                Assert.True(map.PvpAllowed);
            }
            var home = MapCatalog.Get(MapCatalog.HomeOf(faction));
            Assert.Equal(faction, home.HomeOf);
            Assert.Equal($"{region}-1", home.Name);
            Assert.True(home.IsAtStation(WorldConfig.StationPosition));
        }
        var crossing = MapCatalog.Get(MapCatalog.Crossing);
        Assert.Equal("4-1", crossing.Name);
        Assert.False(crossing.HasStation);
        Assert.Null(crossing.Owner);
    }

    [Fact]
    public void Maps_are_linked_as_designed()
    {
        static int Id(string code) => MapCatalog.All.Single(m => m.Name == code).Id;
        static HashSet<string> Links(string code) =>
            MapCatalog.Get(Id(code)).Gates.Select(g => MapCatalog.Get(g.TargetMapId).Name).ToHashSet();

        foreach (var f in new[] { 1, 2, 3 })
        {
            Assert.Equal([$"{f}-2"], Links($"{f}-1"));
            Assert.Equal([$"{f}-1", $"{f}-3", $"{f}-4"], Links($"{f}-2"));
            Assert.Equal([$"{f}-2", $"{f}-4"], Links($"{f}-3"));
            Assert.Equal([$"{f}-2", $"{f}-3", "4-1"], Links($"{f}-4"));
            Assert.Equal(["4-1", $"{f}-6", $"{f}-7", $"{f}-8"], Links($"{f}-5"));
            Assert.Equal([$"{f}-5", $"{f}-7", $"{f}-8"], Links($"{f}-6"));
            Assert.Equal([$"{f}-5", $"{f}-6", $"{f}-8"], Links($"{f}-7"));
            Assert.Equal([$"{f}-5", $"{f}-6", $"{f}-7"], Links($"{f}-8"));
        }
        Assert.Equal(["1-4", "2-4", "3-4", "1-5", "2-5", "3-5", "4-2"], Links("4-1"));
        Assert.Equal(["4-1", "4-3"], Links("4-2"));
        Assert.Equal(["4-2"], Links("4-3"));
    }

    [Fact]
    public void Gates_are_apart_and_clear_of_the_station()
    {
        foreach (var map in MapCatalog.All)
        {
            foreach (var gate in map.Gates)
                Assert.True(Vector2.Distance(gate.Position, WorldConfig.StationPosition) > 400, map.Name);
            for (var i = 0; i < map.Gates.Count; i++)
            for (var j = i + 1; j < map.Gates.Count; j++)
                Assert.True(Vector2.Distance(map.Gates[i].Position, map.Gates[j].Position) > 4 * WorldConfig.GateRange,
                    map.Name);
        }
    }

    [Fact]
    public void Pilots_respawn_at_their_own_nearer_base()
    {
        Assert.Equal(11, MapCatalog.RespawnMapFor(Faction.Helion, 11));
        Assert.Equal(18, MapCatalog.RespawnMapFor(Faction.Helion, 18));
        Assert.Equal(11, MapCatalog.RespawnMapFor(Faction.Helion, 13));
        Assert.Equal(11, MapCatalog.RespawnMapFor(Faction.Helion, MapCatalog.Crossing));
        Assert.Equal(18, MapCatalog.RespawnMapFor(Faction.Helion, 16));
        Assert.Equal(21, MapCatalog.RespawnMapFor(Faction.Vanta, 11)); // not at an enemy base
        Assert.Equal(28, MapCatalog.RespawnMapFor(Faction.Vanta, 37));
        Assert.Equal(38, MapCatalog.RespawnMapFor(Faction.Kestrel, MapCatalog.UberMap));
        Assert.Equal(18, MapCatalog.RespawnMapFor(Faction.Helion, MapCatalog.DeepMap));
    }

    [Fact]
    public void Unknown_saved_map_resolves_to_the_home_map()
    {
        Assert.Equal(MapCatalog.Crossing, MapCatalog.Resolve(MapCatalog.Crossing, Faction.Vanta));
        Assert.Equal(21, MapCatalog.Resolve(999, Faction.Vanta));
        Assert.Equal(21, MapCatalog.Resolve(2, Faction.Vanta)); // a map of the old world
    }

    [Fact]
    public void Gate_in_range_finds_the_nearest_gate_only_within_range()
    {
        var frontier = MapCatalog.Get(MapCatalog.Crossing);
        var gate = frontier.Gates[0];
        Assert.Equal(gate, frontier.GateInRange(gate.Position + new Vector2(WorldConfig.GateRange - 1, 0)));
        Assert.Null(frontier.GateInRange(gate.Position + new Vector2(WorldConfig.GateRange + 1, 0)));
    }
}
