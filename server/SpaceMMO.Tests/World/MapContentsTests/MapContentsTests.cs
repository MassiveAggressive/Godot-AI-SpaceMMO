using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapContentsTests
{
    [Fact]
    public void The_spawners_of_every_map_hold_exactly_the_kinds_its_contents_list()
    {
        foreach (var map in MapCatalog.All)
        {
            var spawned = MapLayout.For(map).Select(s => s.Type).Distinct().OrderBy(t => t).ToList();
            var listed = MapContents.Creatures(map).Select(c => c.Type).Distinct().OrderBy(t => t).ToList();
            Assert.Equal(listed, spawned);
        }
    }

    [Fact]
    public void Each_crystal_grows_in_its_own_regions_of_5_5_and_iridium_only_there()
    {
        var fields = MapCatalog.Get(MapCatalog.PirateFields);
        var regions = MapContents.OreRegions(fields);
        Assert.Equal(3, regions.Count);
        foreach (var crystal in MaterialCatalog.CrystalTypes)
            Assert.Contains(regions, r => r.Crystals.Any(c => c.Type == crystal));
        Assert.Contains(regions, r => r.Crystals.All(c => c.Type != MaterialType.Iridium)); // not everywhere
        foreach (var other in MapCatalog.All.Where(m => m is { Pirate: false } or { IsMoon: false } && m.Id != MapCatalog.PirateFields))
            Assert.DoesNotContain(MapContents.OreRegions(other), r => r.Crystals.Any(c => MaterialCatalog.Get(c.Type).Pirate));
        foreach (var moon in MapCatalog.All.Where(m => m is { Pirate: true, IsMoon: true }))
            Assert.DoesNotContain(MapContents.OreRegions(moon), r => r.Crystals.Any(c => c.Type == MaterialType.Iridium));

        var events = new RecordingMapEvents();
        var map = new Map(events, new Random(5), [], fields, oreFields: MapLayout.OreFieldsFor(fields));
        map.Update(0);
        foreach (var ore in map.Ores)
        {
            var region = regions.Single(r => Vector2.Distance(r.Center, ore.Position) <= r.Radius + 0.01f);
            Assert.Contains(region.Crystals, c => c.Type == ore.Type);
        }
    }

    [Fact]
    public void Shared_maps_grow_far_more_valuable_ore_than_the_factions_maps()
    {
        static long Best(MapDefinition map) =>
            MapContents.OreRegions(map).SelectMany(r => r.Crystals).Max(c => MaterialCatalog.Get(c.Type).SellPrice);

        var faction = MapCatalog.All.Where(m => m.Owner is not null && m.MoonJob != MoonJob.Hunting).ToList();
        var shared = MapCatalog.All.Where(m => m.Owner is null && !m.Pirate && m.MoonJob != MoonJob.Hunting).ToList();
        Assert.True(shared.Min(Best) >= 5 * faction.Max(Best));
        Assert.All(faction, m => Assert.Null(MapContents.RichOre(m)));
        Assert.All(shared, m => Assert.Equal(m.IsMoon, MapContents.RichOre(m) is null));
        var mining = MapCatalog.Get(MapCatalog.MiningMap);
        Assert.True(MapContents.OreRegions(mining).Count > MapContents.OreRegions(MapCatalog.Get(MapCatalog.Crossing)).Count);
    }

    [Fact]
    public void Mining_moons_have_twice_the_ore_of_their_planet_and_hunting_moons_more_npcs_on_less_space()
    {
        static int Npcs(MapDefinition map) => MapContents.Creatures(map).Sum(c => c.Count);

        foreach (var moon in MapCatalog.All.Where(m => m.IsMoon))
        {
            var planet = MapCatalog.Get(moon.Planet!.Value);
            if (moon.MoonJob == MoonJob.Mining)
            {
                if (moon.Owner is not null)
                    Assert.Equal(2 * MapContents.OreRegions(planet).Count, MapContents.OreRegions(moon).Count);
                Assert.True(Npcs(moon) * 2 < Npcs(planet), moon.Name);
                continue;
            }
            Assert.Empty(MapContents.OreRegions(moon));
            Assert.True(Npcs(moon) / (moon.Width * moon.Height) > 1.5f * Npcs(planet) / (planet.Width * planet.Height), moon.Name);
        }
    }

    [Fact]
    public void Npcs_leave_the_boosting_materials_and_pirates_their_own()
    {
        var home = MapContents.CreatureMaterials(MapCatalog.Default);
        Assert.Equal(MaterialCatalog.Boosting, home);
        var pirates = MapContents.CreatureMaterials(MapCatalog.Get(MapCatalog.PirateGate));
        Assert.Contains(MaterialType.Helium3, pirates);
        Assert.Contains(MaterialType.Tritium, pirates);
    }
}
