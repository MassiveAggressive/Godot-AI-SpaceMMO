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
            Assert.False(gate.ExitOnly && back.ExitOnly); // one side at least jumps
            Assert.Equal(gate.Position, map.Clamp(gate.Position)); // on the map
        }
    }

    [Fact]
    public void Arrival_is_in_the_middle_of_the_gate_on_the_target_map()
    {
        foreach (var gate in MapCatalog.All.SelectMany(m => m.Gates).Where(g => !g.ExitOnly))
        {
            var (mapId, position) = MapCatalog.Arrival(gate);
            var exit = MapCatalog.Get(mapId).FindGate(gate.TargetGateId)!;
            Assert.Equal(gate.TargetMapId, mapId);
            Assert.Equal(exit.Position, position);
        }
    }

    [Fact]
    public void Every_faction_has_ten_maps_with_bases_on_the_first_and_the_last()
    {
        Assert.Equal(42, MapCatalog.All.Count(m => !m.IsMoon));
        foreach (var faction in Factions.All)
        {
            var region = MapCatalog.RegionOf(faction);
            for (var number = 1; number <= 10; number++)
            {
                var map = MapCatalog.Get(MapCatalog.IdOf(region, number));
                Assert.Equal($"{region}-{number}", map.Name);
                Assert.Equal(faction, map.Owner);
                Assert.Equal(number, map.Tier);
                Assert.Equal(number is 1 or 10, map.HasStation);
                Assert.True(map.PvpAllowed);
            }
            var home = MapCatalog.Get(MapCatalog.HomeOf(faction));
            Assert.Equal(faction, home.HomeOf);
            Assert.Equal($"{region}-1", home.Name);
            Assert.True(home.IsAtStation(home.StationPosition));
        }
        var crossing = MapCatalog.Get(MapCatalog.Crossing);
        Assert.Equal("4-1", crossing.Name);
        Assert.False(crossing.HasStation);
        Assert.Null(crossing.Owner);
        for (var number = 1; number <= 6; number++)
        {
            var shared = MapCatalog.Get(MapCatalog.IdOf(4, number));
            Assert.Equal(4000f, shared.Width); // twice as wide as the others
            Assert.Equal(2400f, shared.Height);
            Assert.False(shared.HasStation);
        }
    }

    [Fact]
    public void Every_map_is_reached_from_every_home_and_the_far_base_is_five_jumps_away()
    {
        foreach (var faction in Factions.All)
        {
            var home = MapCatalog.HomeOf(faction);
            var jumps = new Dictionary<int, int> { [home] = 0 };
            var queue = new Queue<int>([home]);
            while (queue.TryDequeue(out var id))
                foreach (var gate in MapCatalog.Get(id).Gates.Where(g => !g.ExitOnly))
                    if (jumps.TryAdd(gate.TargetMapId, jumps[id] + 1)) queue.Enqueue(gate.TargetMapId);
            Assert.Equal(MapCatalog.All.Count, jumps.Count);
            Assert.Equal(5, jumps[MapCatalog.IdOf(MapCatalog.RegionOf(faction), 10)]);
        }
    }

    [Fact]
    public void Maps_are_linked_as_designed()
    {
        static int Id(string code) => MapCatalog.All.Single(m => m.Name == code).Id;
        static HashSet<string> Links(string code) =>
            MapCatalog.Get(Id(code)).Gates.Select(g => MapCatalog.Get(g.TargetMapId)).Where(m => !m.IsMoon).Select(m => m.Name).ToHashSet();

        foreach (var f in new[] { 1, 2, 3 })
        {
            Assert.Equal([$"{f}-2", $"{f}-3"], Links($"{f}-1"));
            Assert.Equal([$"{f}-1", $"{f}-3"], Links($"{f}-2"));
            Assert.Equal([$"{f}-1", $"{f}-2", $"{f}-4", $"{f}-5"], Links($"{f}-3"));
            Assert.Equal([$"{f}-3", $"{f}-5"], Links($"{f}-4"));
            Assert.Equal([$"{f}-3", $"{f}-4", $"{f}-6"], Links($"{f}-5"));
            Assert.Equal(["4-1", $"{f}-5", $"{f}-7", $"{f}-8"], Links($"{f}-6"));
            Assert.Equal([$"{f}-6", $"{f}-8"], Links($"{f}-7"));
            Assert.Equal([$"{f}-6", $"{f}-7", $"{f}-9", $"{f}-10"], Links($"{f}-8"));
            Assert.Equal([$"{f}-8", $"{f}-10"], Links($"{f}-9"));
            Assert.Equal([$"{f}-8", $"{f}-9"], Links($"{f}-10"));
        }
        Assert.Equal(["1-6", "2-6", "3-6", "4-2", "4-3", "5-1"], Links("4-1"));
        Assert.Equal(["4-1", "4-4"], Links("4-2"));
        Assert.Equal(["4-1", "4-4"], Links("4-3"));
        Assert.Equal(["4-2", "4-3", "4-5"], Links("4-4"));
        Assert.Equal(["4-4", "4-6"], Links("4-5"));
        Assert.Equal(["4-5"], Links("4-6"));
    }

    [Fact]
    public void The_pirate_maps_open_from_4_1_and_go_round_one_way_back_to_5_1()
    {
        static string Code(int id) => MapCatalog.Get(id).Name;
        static string[] Jumps(string code) => MapCatalog.All.Single(m => m.Name == code).Gates
            .Where(g => !g.ExitOnly && !MapCatalog.Get(g.TargetMapId).IsMoon).Select(g => Code(g.TargetMapId)).Order().ToArray();

        Assert.Equal(["1-6", "2-6", "3-6", "4-2", "4-3", "5-1"], Jumps("4-1"));
        Assert.Equal(["4-1", "5-2", "5-3"], Jumps("5-1"));
        Assert.Equal(["5-4"], Jumps("5-2"));
        Assert.Equal(["5-4"], Jumps("5-3"));
        Assert.Equal(["5-5", "5-6"], Jumps("5-4"));
        Assert.Equal(["5-1"], Jumps("5-5"));
        Assert.Equal(["5-1"], Jumps("5-6"));
        for (var id = MapCatalog.PirateGate; id <= MapCatalog.PirateLair; id++)
        {
            var map = MapCatalog.Get(id);
            Assert.True(map.Pirate);
            Assert.Null(map.Owner);
            Assert.Equal(10, map.Tier);
            Assert.Equal(id == MapCatalog.PirateOutpost, map.HasStation);
            Assert.Equal(id == MapCatalog.PirateOutpost, map.Outpost);
        }
        Assert.DoesNotContain(MapCatalog.All, m => m.Pirate != (m.Name[0] == '5'));

        // Only the outpost's station has no hangar.
        var outpost = MapCatalog.Get(MapCatalog.PirateOutpost);
        Assert.True(outpost.IsAtStation(MapCatalog.Default.StationPosition));
        Assert.False(outpost.IsAtHangar(MapCatalog.Default.StationPosition));
        Assert.True(outpost.IsAtOutpost(MapCatalog.Default.StationPosition));
        var home = MapCatalog.Get(MapCatalog.HomeOf(Faction.Helion));
        Assert.True(home.IsAtHangar(MapCatalog.Default.StationPosition));
        Assert.False(home.IsAtOutpost(MapCatalog.Default.StationPosition));
    }

    [Fact]
    public void An_exit_only_gate_is_where_ships_come_out_and_cannot_be_jumped_through()
    {
        var north = MapCatalog.Get(MapCatalog.PirateNorth);
        var exit = north.Gates.Single(g => g.ExitOnly);
        Assert.Equal(MapCatalog.PirateGate, exit.TargetMapId);
        Assert.Null(north.GateInRange(exit.Position));

        var gate = MapCatalog.Get(MapCatalog.PirateGate);
        var way = gate.Gates.Single(g => g.TargetMapId == MapCatalog.PirateNorth);
        Assert.False(way.ExitOnly);
        Assert.Equal(way, gate.GateInRange(way.Position));
        Assert.Equal((MapCatalog.PirateNorth, exit.Position), MapCatalog.Arrival(way));

        // Out of 5-5 to 5-1, onto a gate there that does not lead back.
        var homeward = MapCatalog.Get(MapCatalog.PirateFields).Gates.Single(g => !g.ExitOnly);
        var (mapId, at) = MapCatalog.Arrival(homeward);
        Assert.Equal(MapCatalog.PirateGate, mapId);
        Assert.Null(gate.GateInRange(at));
    }

    [Fact]
    public void Gates_are_apart_and_clear_of_the_station()
    {
        foreach (var map in MapCatalog.All)
        {
            foreach (var gate in map.Gates)
                Assert.True(Vector2.Distance(gate.Position, map.StationPosition) > 400, map.Name);
            for (var i = 0; i < map.Gates.Count; i++)
            for (var j = i + 1; j < map.Gates.Count; j++)
                Assert.True(Vector2.Distance(map.Gates[i].Position, map.Gates[j].Position) > 4 * WorldConfig.GateRange,
                    map.Name);
        }
    }

    [Fact]
    public void Pilots_respawn_at_their_own_nearer_base()
    {
        Assert.Equal(101, MapCatalog.RespawnMapFor(Faction.Helion, 101));
        Assert.Equal(110, MapCatalog.RespawnMapFor(Faction.Helion, 110));
        Assert.Equal(101, MapCatalog.RespawnMapFor(Faction.Helion, 105));
        Assert.Equal(110, MapCatalog.RespawnMapFor(Faction.Helion, MapCatalog.Crossing)); // 3 jumps away, 1-1 is 4
        Assert.Equal(110, MapCatalog.RespawnMapFor(Faction.Helion, 106));
        Assert.Equal(201, MapCatalog.RespawnMapFor(Faction.Vanta, 101)); // not at an enemy base
        Assert.Equal(210, MapCatalog.RespawnMapFor(Faction.Vanta, 307));
        Assert.Equal(310, MapCatalog.RespawnMapFor(Faction.Kestrel, MapCatalog.UberMap));
        Assert.Equal(110, MapCatalog.RespawnMapFor(Faction.Helion, MapCatalog.DeepMap));
        Assert.Equal(210, MapCatalog.RespawnMapFor(Faction.Vanta, MapCatalog.PirateOutpost)); // the outpost is no base
        Assert.Equal(310, MapCatalog.RespawnMapFor(Faction.Kestrel, MapCatalog.PirateFields));
    }

    [Fact]
    public void Moons_hang_on_their_planet_and_the_factions_have_equal_shares()
    {
        var moons = MapCatalog.All.Where(m => m.IsMoon).ToList();
        Assert.Equal(42, moons.Count);
        foreach (var moon in moons)
        {
            var planet = MapCatalog.Get(moon.Planet!.Value);
            Assert.False(planet.IsMoon);
            Assert.StartsWith(planet.Name + "-", moon.Name);
            Assert.Equal((planet.Owner, planet.Tier, planet.Pirate), (moon.Owner, moon.Tier, moon.Pirate));
            Assert.False(moon.HasStation);
            Assert.NotEqual(MoonJob.None, moon.MoonJob);
            var gate = Assert.Single(moon.Gates);
            Assert.False(gate.ExitOnly); // the pirates' moons too have a way back
            Assert.Equal(planet.Id, gate.TargetMapId);
            Assert.False(planet.FindGate(gate.TargetGateId)!.ExitOnly);
            Assert.Same(StarSystemCatalog.Of(planet.Id), StarSystemCatalog.Of(moon.Id));
            Assert.Equal(0, MapCatalog.NumberOf(moon.Id));
        }
        foreach (var faction in Factions.All)
        {
            Assert.Equal(5, moons.Count(m => m.Owner == faction && m.MoonJob == MoonJob.Mining));
            Assert.Equal(5, moons.Count(m => m.Owner == faction && m.MoonJob == MoonJob.Hunting));
        }
        Assert.Equal(2103, MapCatalog.Get(MapCatalog.MoonIdOf(210, 3)).Id);
        Assert.Equal("2-10-3", MapCatalog.Get(2103).Name);
        Assert.Equal(110, MapCatalog.RespawnMapFor(Faction.Helion, MapCatalog.MoonIdOf(MapCatalog.MiningMap, 1)));
        Assert.Equal(101, MapCatalog.RespawnMapFor(Faction.Helion, MapCatalog.MoonIdOf(101, 1)));
    }

    [Fact]
    public void Unknown_saved_map_resolves_to_the_home_map()
    {
        Assert.Equal(MapCatalog.Crossing, MapCatalog.Resolve(MapCatalog.Crossing, Faction.Vanta));
        Assert.Equal(201, MapCatalog.Resolve(999, Faction.Vanta));
        Assert.Equal(201, MapCatalog.Resolve(28, Faction.Vanta)); // an id of the old world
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
