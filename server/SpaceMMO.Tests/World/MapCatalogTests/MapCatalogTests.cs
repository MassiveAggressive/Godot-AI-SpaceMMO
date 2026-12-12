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
    public void Arrival_is_on_the_target_map_near_but_outside_its_gate()
    {
        foreach (var gate in MapCatalog.All.SelectMany(m => m.Gates))
        {
            var (mapId, position) = MapCatalog.Arrival(gate);
            var exit = MapCatalog.Get(mapId).FindGate(gate.TargetGateId)!;
            var distance = Vector2.Distance(position, exit.Position);
            Assert.Equal(gate.TargetMapId, mapId);
            Assert.True(distance > WorldConfig.GateRange, $"gate {gate.Id}: arrives inside the way back");
            Assert.True(distance < WorldConfig.GateRange * 2, $"gate {gate.Id}: arrives too far away");
        }
    }

    [Fact]
    public void Every_faction_has_a_peaceful_home_map_with_a_station()
    {
        foreach (var faction in Factions.All)
        {
            var home = MapCatalog.Get(MapCatalog.HomeOf(faction));
            Assert.Equal(faction, home.HomeOf);
            Assert.True(home.HasStation);
            Assert.False(home.PvpAllowed);
            Assert.True(home.IsAtStation(WorldConfig.StationPosition));
        }
        Assert.False(MapCatalog.Get(MapCatalog.Frontier).IsAtStation(WorldConfig.StationPosition));
    }

    [Fact]
    public void Unknown_saved_map_resolves_to_the_home_map()
    {
        Assert.Equal(MapCatalog.Frontier, MapCatalog.Resolve(MapCatalog.Frontier, Faction.Vanta));
        Assert.Equal(MapCatalog.Noktis, MapCatalog.Resolve(999, Faction.Vanta));
    }

    [Fact]
    public void Gate_in_range_finds_the_nearest_gate_only_within_range()
    {
        var frontier = MapCatalog.Get(MapCatalog.Frontier);
        var gate = frontier.Gates[0];
        Assert.Equal(gate, frontier.GateInRange(gate.Position + new Vector2(WorldConfig.GateRange - 1, 0)));
        Assert.Null(frontier.GateInRange(gate.Position + new Vector2(WorldConfig.GateRange + 1, 0)));
    }
}
