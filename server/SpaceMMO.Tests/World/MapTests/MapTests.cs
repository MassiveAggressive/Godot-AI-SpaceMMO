using System.Numerics;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapTests
{
    [Fact]
    public void Spawned_ships_get_unique_ids_near_the_spawn_center()
    {
        var map = new Map(new Random(1));
        var a = map.SpawnPlayerShip("Alpha", 0);
        var b = map.SpawnPlayerShip("Bravo", 0);

        Assert.NotEqual(a.Id, b.Id);
        Assert.Equal(EntityKind.PlayerShip, a.Kind);
        Assert.Equal(2, map.Ships.Count);
        foreach (var ship in map.Ships)
            Assert.True(Vector2.Distance(ship.Move.PositionAt(0), WorldConfig.SpawnCenter) <= WorldConfig.SpawnRadius + 0.001f);
    }

    [Fact]
    public void Move_starts_from_the_current_position()
    {
        var map = new Map(new Random(1));
        var ship = map.SpawnPlayerShip("Alpha", 0);
        var start = ship.Move.PositionAt(0);

        map.MoveTo(ship, start + new Vector2(300, 0), 0);
        // After 5 s at 30 m/s the ship is 150 m along; a new order starts from there.
        var state = map.MoveTo(ship, start, 5000);

        Assert.Equal(start.X + 150f, state.From.X, 2);
        Assert.Equal(start, state.To);
        Assert.Equal(5000L, state.StartTimeMs);
        Assert.Equal(WorldConfig.DefaultShipSpeed, state.Speed);
    }

    [Fact]
    public void Move_target_is_clamped_to_the_map()
    {
        var map = new Map(new Random(1));
        var ship = map.SpawnPlayerShip("Alpha", 0);

        var state = map.MoveTo(ship, new Vector2(-500, WorldConfig.MapHeight + 500), 0);

        Assert.Equal(new Vector2(0, WorldConfig.MapHeight), state.To);
    }

    [Fact]
    public void Removed_ship_is_gone()
    {
        var map = new Map(new Random(1));
        var ship = map.SpawnPlayerShip("Alpha", 0);

        Assert.True(map.Remove(ship.Id));
        Assert.Null(map.Find(ship.Id));
        Assert.False(map.Remove(ship.Id));
    }
}
