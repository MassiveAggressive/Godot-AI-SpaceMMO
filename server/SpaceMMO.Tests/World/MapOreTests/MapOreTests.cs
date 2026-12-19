using System.Numerics;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapOreTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    /// <summary>One field of <paramref name="count"/> crystals, no NPCs.</summary>
    private Map FieldMap(int count = 5, int growMs = 2000) =>
        new(_events, new Random(7), [], MapCatalog.Get(MapCatalog.PirateFields),
            oreFields: [new OreFieldConfig(new Vector2(1000, 600), Radius: 50, count, growMs)]);

    [Fact]
    public void A_field_is_full_from_the_start_and_its_crystals_lie_in_it()
    {
        var map = FieldMap(count: 6);
        map.Update(0);
        Assert.Equal(6, map.Ores.Count);
        Assert.Equal(6, _events.OresSpawned.Count);
        Assert.All(map.Ores, ore => Assert.True(Vector2.Distance(ore.Position, new Vector2(1000, 600)) <= 50.01f));
        Assert.Equal(6, map.Ores.Select(o => o.Id).Distinct().Count());
    }

    [Fact]
    public void A_ship_sent_to_a_crystal_picks_it_up_once_on_it_and_the_field_grows_another()
    {
        var map = FieldMap(count: 3, growMs: 2000);
        map.Update(0);
        var ore = map.Ores[0];
        var player = map.SpawnPlayerShip("Alpha", 0, position: ore.Position + new Vector2(30, 0));

        map.CollectOre(player, ore.Id, 0);
        Run(map, 0, 3000);

        Assert.Equal([(player.Id, ore)], _events.OresCollected);
        Assert.Equal(0, player.CollectOreId);
        Assert.DoesNotContain(ore, map.Ores);
        Run(map, 3050, 6000); // grows back within its time
        Assert.Equal(3, map.Ores.Count);
    }

    [Fact]
    public void Flying_over_a_crystal_does_not_pick_it_up_and_another_move_gives_it_up()
    {
        var map = FieldMap(count: 1);
        map.Update(0);
        var ore = map.Ores[0];
        var player = map.SpawnPlayerShip("Alpha", 0, position: ore.Position + new Vector2(-30, 0));

        map.MoveTo(player, ore.Position + new Vector2(30, 0), 0); // straight over it
        Run(map, 0, 4000);
        Assert.Empty(_events.OresCollected);

        map.CollectOre(player, ore.Id, 4000);
        map.MoveTo(player, ore.Position + new Vector2(0, 60), 4050);
        Run(map, 4050, 8000);
        Assert.Empty(_events.OresCollected);
        Assert.Single(map.Ores);
    }

    [Fact]
    public void The_first_ship_on_a_crystal_gets_it()
    {
        var map = FieldMap(count: 1);
        map.Update(0);
        var ore = map.Ores[0];
        var near = map.SpawnPlayerShip("Near", 0, position: ore.Position + new Vector2(10, 0));
        var far = map.SpawnPlayerShip("Far", 0, position: ore.Position + new Vector2(-40, 0));

        map.CollectOre(near, ore.Id, 0);
        map.CollectOre(far, ore.Id, 0);
        Run(map, 0, 3000);

        Assert.Equal([(near.Id, ore)], _events.OresCollected);
        Assert.Equal(0, far.CollectOreId); // the other one gave up
    }

    [Fact]
    public void An_unknown_crystal_is_ignored()
    {
        var map = FieldMap(count: 1);
        map.Update(0);
        var player = map.SpawnPlayerShip("Alpha", 0, position: new Vector2(300, 300));
        map.CollectOre(player, 999, 0);
        Assert.Equal(0, player.CollectOreId);
        Assert.False(player.Move.IsMovingAt(0));
    }
}
