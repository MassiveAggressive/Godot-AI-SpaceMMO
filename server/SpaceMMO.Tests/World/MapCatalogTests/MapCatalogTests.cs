using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Tests;

public class MapCatalogTests
{
    [Fact]
    public void Map_ids_are_unique()
    {
        Assert.Equal(MapCatalog.All.Count, MapCatalog.All.Select(m => m.Id).Distinct().Count());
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
    public void The_pirate_maps_have_an_outpost_and_no_owner()
    {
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
    public void Every_map_has_a_tower_in_two_corners_apart_and_clear_of_the_middle()
    {
        foreach (var map in MapCatalog.All)
        {
            Assert.Equal([TowerSide.Left, TowerSide.Right], map.Towers.Select(tower => tower.Side));
            foreach (var tower in map.Towers)
            {
                Assert.Equal(map.Id, tower.MapId);
                Assert.Equal(tower, map.Tower(tower.Side));
                Assert.True(map.Contains(tower.Position));
                Assert.True(Vector2.Distance(tower.Position, map.Center) > 400, map.Name);
            }
            Assert.True(map.Towers[0].Position.X < map.Center.X && map.Towers[0].Position.Y < map.Center.Y);
            Assert.True(map.Towers[1].Position.X > map.Center.X && map.Towers[1].Position.Y > map.Center.Y);
        }
    }

    [Fact]
    public void Portals_lie_in_the_middle_and_lead_both_ways()
    {
        foreach (var map in MapCatalog.All.Where(m => m.Portal is not null))
        {
            Assert.Equal(map.Center, map.Portal!.Position);
            Assert.False(map.HasStation);
            Assert.All(map.Portal.Exits, exit => Assert.Contains(map.Id, MapCatalog.Get(exit).Portal!.Exits));
        }
        Assert.Equal(7 * 2, MapCatalog.All.Sum(m => m.Portal?.Exits.Count ?? 0));
    }

    [Fact]
    public void Towers_portals_and_stations_shelter_ships_close_to_them()
    {
        var home = MapCatalog.Default;
        var tower = home.Tower(TowerSide.Right);
        Assert.Equal(tower, home.TowerAt(tower.Position + new Vector2(WorldConfig.ShelterRadius - 1, 0)));
        Assert.True(home.IsSheltered(tower.Position));
        Assert.False(home.IsSheltered(tower.Position + new Vector2(WorldConfig.ShelterRadius + 1, 0)));
        Assert.True(home.IsSheltered(home.StationPosition));
        Assert.False(home.IsAtPortal(home.Center));

        var crossing = MapCatalog.Get(MapCatalog.Crossing);
        Assert.True(crossing.IsAtPortal(crossing.Center));
        Assert.True(crossing.IsSheltered(crossing.Center));
        Assert.Equal(3, crossing.Shelters.Count());
    }

    [Fact]
    public void Pilots_respawn_at_their_own_nearer_base()
    {
        Assert.Equal(101, MapCatalog.RespawnMapFor(Faction.Helion, 101));
        Assert.Equal(110, MapCatalog.RespawnMapFor(Faction.Helion, 110));
        Assert.Equal(101, MapCatalog.RespawnMapFor(Faction.Helion, 105));
        Assert.Equal(110, MapCatalog.RespawnMapFor(Faction.Helion, MapCatalog.Crossing)); // beyond the home system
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
}
