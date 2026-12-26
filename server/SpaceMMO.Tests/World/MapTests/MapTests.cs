using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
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
        Assert.Equal(WorldConfig.PortalCooldownMs, Map.PortalReadyInMs(ship, 10_000));
        Assert.Equal(1000, Map.PortalReadyInMs(ship, 10_000 + WorldConfig.PortalCooldownMs - 1000));
        Assert.Equal(0, Map.PortalReadyInMs(ship, 10_000 + WorldConfig.PortalCooldownMs));
        Assert.Equal(0, Map.PortalReadyInMs(ship, 60_000));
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
            Assert.True(Vector2.Distance(ship.PositionAt(0), MapCatalog.Default.Center) <= WorldConfig.SpawnRadius + 0.001f);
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
    public void Move_target_may_be_far_past_the_edges()
    {
        var map = NewMap();
        var ship = map.SpawnPlayerShip("Alpha", 0);

        map.MoveTo(ship, new Vector2(-5000, WorldConfig.DefaultMapHeight + 5000), 0);
        Assert.Equal(new Vector2(-5000, WorldConfig.DefaultMapHeight + 5000), ship.Move.To);

        map.MoveTo(ship, new Vector2(float.NaN, 0), 10);
        Assert.Equal(new Vector2(-5000, WorldConfig.DefaultMapHeight + 5000), ship.Move.To); // nonsense is ignored
    }

    [Fact]
    public void A_player_past_the_edges_takes_damage_after_three_seconds_then_every_second()
    {
        var map = NewMap();
        var ship = map.SpawnPlayerShip("Alpha", 0);
        var hull = ship.Stats.MaxHull;
        var step = (int)(hull * WorldConfig.RadiationDamageShare);
        ship.Move = MoveState.Stationary(new Vector2(-50, 300), 0);

        map.Update(0);
        map.Update(WorldConfig.RadiationGraceMs - 50);
        Assert.Equal(hull, ship.Hull); // not in the first three seconds
        map.Update(WorldConfig.RadiationGraceMs);
        Assert.Equal(hull - step, ship.Hull);
        Assert.Contains((0, ship.Id, step), _events.RocketHits);
        map.Update(WorldConfig.RadiationGraceMs + 500);
        Assert.Equal(hull - step, ship.Hull);
        map.Update(WorldConfig.RadiationGraceMs + WorldConfig.RadiationDamageEveryMs);
        Assert.Equal(hull - 2 * step, ship.Hull);

        // Back on the map: no more damage.
        ship.Move = MoveState.Stationary(new Vector2(50, 300), 4500);
        map.Update(5000);
        Assert.True(ship.Hull >= hull - 2 * step); // it may mend

        ship.Move = MoveState.Stationary(new Vector2(50, -50), 5000);
        for (var t = 5000L; t < 5000 + WorldConfig.RadiationGraceMs + 25 * WorldConfig.RadiationDamageEveryMs && !ship.IsDead; t += 50) map.Update(t);
        Assert.True(ship.IsDead);
        Assert.Contains($"died {ship.Id} by 0", _events.Log);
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
