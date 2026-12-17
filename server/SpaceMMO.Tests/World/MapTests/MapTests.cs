using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapTests
{
    private readonly RecordingMapEvents _events = new();

    private Map NewMap() => new(_events, new Random(1));

    [Fact]
    public void A_ship_that_just_came_onto_a_map_waits_before_using_a_gate()
    {
        var map = NewMap();
        var ship = map.SpawnPlayerShip("Alpha", 10_000);
        Assert.Equal(WorldConfig.GateCooldownMs, Map.GateReadyInMs(ship, 10_000));
        Assert.Equal(1000, Map.GateReadyInMs(ship, 10_000 + WorldConfig.GateCooldownMs - 1000));
        Assert.Equal(0, Map.GateReadyInMs(ship, 10_000 + WorldConfig.GateCooldownMs));
        Assert.Equal(0, Map.GateReadyInMs(ship, 60_000));
    }

    [Fact]
    public void Spawned_ships_get_unique_ids_near_the_spawn_center()
    {
        var map = NewMap();
        var a = map.SpawnPlayerShip("Alpha", 0);
        var b = map.SpawnPlayerShip("Bravo", 0);

        Assert.NotEqual(a.Id, b.Id);
        Assert.Equal(EntityKind.PlayerShip, a.Kind);
        Assert.Equal(ShipType.Starter, a.Type);
        Assert.Equal(a.Stats.MaxHull, a.Hull);
        Assert.Equal(2, map.Ships.Count);
        Assert.Contains($"spawned {a.Id}", _events.Log);
        foreach (var ship in map.Ships)
            Assert.True(Vector2.Distance(ship.PositionAt(0), WorldConfig.SpawnCenter) <= WorldConfig.SpawnRadius + 0.001f);
    }

    [Fact]
    public void Move_starts_from_the_current_position()
    {
        var map = NewMap();
        var ship = map.SpawnPlayerShip("Alpha", 0);
        var start = ship.PositionAt(0);
        var speed = ShipCatalog.Get(ShipType.Starter).Speed;

        map.MoveTo(ship, start + new Vector2(300, 0), 0);
        // After 5 s the ship is speed * 5 along; a new order starts from there.
        map.MoveTo(ship, start, 5000);

        Assert.Equal(start.X + speed * 5f, ship.Move.From.X, 2);
        Assert.Equal(start, ship.Move.To);
        Assert.Equal(5000L, ship.Move.StartTimeMs);
        Assert.Equal(speed, ship.Move.Speed);
        Assert.Equal(2, _events.Log.Count(e => e == $"moved {ship.Id}"));
    }

    [Fact]
    public void Move_target_is_clamped_to_the_map()
    {
        var map = NewMap();
        var ship = map.SpawnPlayerShip("Alpha", 0);

        map.MoveTo(ship, new Vector2(-500, WorldConfig.MapHeight + 500), 0);

        Assert.Equal(new Vector2(0, WorldConfig.MapHeight), ship.Move.To);
    }

    [Fact]
    public void Removed_player_is_gone_and_reported()
    {
        var map = NewMap();
        var ship = map.SpawnPlayerShip("Alpha", 0);

        map.RemovePlayerShip(ship);

        Assert.Null(map.Find(ship.Id));
        Assert.Contains($"removed {ship.Id}", _events.Log);
    }
}
