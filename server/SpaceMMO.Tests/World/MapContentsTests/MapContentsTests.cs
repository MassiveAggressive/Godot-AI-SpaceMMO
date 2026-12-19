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
    public void Each_crystal_grows_in_its_own_regions_of_5_3_and_only_there()
    {
        var fields = MapCatalog.Get(MapCatalog.PirateFields);
        var regions = MapContents.OreRegions(fields);
        Assert.Equal(3, regions.Count);
        foreach (var crystal in MaterialCatalog.CrystalTypes)
            Assert.Contains(regions, r => r.Crystals.Any(c => c.Type == crystal));
        Assert.Contains(regions, r => r.Crystals.All(c => c.Type != MaterialType.Iridium)); // not everywhere
        Assert.All(MapCatalog.All.Where(m => m.Id != MapCatalog.PirateFields), m => Assert.Empty(MapContents.OreRegions(m)));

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
    public void Npcs_leave_the_boosting_materials_and_pirates_their_own()
    {
        var home = MapContents.CreatureMaterials(MapCatalog.Get(11));
        Assert.Equal(MaterialCatalog.Boosting, home);
        var pirates = MapContents.CreatureMaterials(MapCatalog.Get(MapCatalog.PirateGate));
        Assert.Contains(MaterialType.Helium3, pirates);
        Assert.Contains(MaterialType.Tritium, pirates);
    }
}
