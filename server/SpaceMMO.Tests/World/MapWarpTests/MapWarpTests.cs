using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapWarpTests
{
    private const int TickMs = 50;
    private static readonly Vector2 Open = new(500, 700);
    private static readonly WarpTarget Target = new(103, TowerSide.Left);

    private readonly RecordingMapEvents _events = new();
    private readonly Map _map;
    private readonly ShipEntity _pilot;

    public MapWarpTests()
    {
        _map = new Map(_events, new Random(1)) { SafeZones = true };
        _events.SetOff = _map.RemovePlayerShip;
        _pilot = Spawn("Alpha", Open, Faction.Helion);
    }

    private ShipEntity Spawn(string name, Vector2 at, Faction faction) =>
        _map.SpawnPlayerShip(name, 0, at, Hangars.Veteran(), faction);

    private void Run(long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) _map.Update(t);
    }

    /// <summary>When the ship sets off (it leaves the map then).</summary>
    private long SetsOffAt(long fromMs)
    {
        for (var t = fromMs; t < fromMs + 60_000; t += TickMs)
        {
            _map.Update(t);
            if (_events.Warps.Count > 0) return t;
        }
        throw new Xunit.Sdk.XunitException("It never set off.");
    }

    [Fact]
    public void Out_in_the_open_a_ship_sets_off_after_six_seconds_and_may_fly_meanwhile()
    {
        _map.BeginWarp(_pilot, Target, 0);
        _map.MoveTo(_pilot, Open + new Vector2(100, 0), 0);
        Assert.Equal(WarpRules.OpenPrepareMs, SetsOffAt(0));
        Assert.Equal((_pilot.Id, Target), _events.Warps.Single());
        Assert.Null(_map.Find(_pilot.Id));
    }

    [Theory]
    [InlineData(200f, 168f)] // the left tower
    [InlineData(1000f, 600f)] // the station
    public void In_a_safe_zone_it_takes_two_seconds(float x, float y)
    {
        _pilot.Move = MoveState.Stationary(new Vector2(x, y), 0);
        _map.BeginWarp(_pilot, Target, 0);
        Assert.Equal(WarpRules.ShelteredPrepareMs, SetsOffAt(0));
    }

    [Fact]
    public void Leaving_the_safe_zone_makes_it_the_open_time_and_reaching_one_two_seconds_at_most()
    {
        var tower = MapCatalog.Default.Tower(TowerSide.Left).Position;
        _pilot.Move = MoveState.Stationary(tower, 0);
        _map.BeginWarp(_pilot, Target, 0);
        Run(0, 1000);
        _pilot.Move = MoveState.Stationary(Open, 1000);
        Run(1050, 3000);
        Assert.Empty(_events.Warps);
        Assert.Equal(WarpRules.OpenPrepareMs, _pilot.Warp!.EndsMs);

        _pilot.Move = MoveState.Stationary(tower, 3000);
        Assert.Equal(3050 + WarpRules.ShelteredPrepareMs, SetsOffAt(3050));
    }

    [Fact]
    public void Damage_in_the_open_breaks_a_warp_whoever_does_it()
    {
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(3), [spawner]) { SafeZones = true };
        map.Update(0);
        var npc = map.AliveShips.Single();
        var pilot = map.SpawnPlayerShip("Alpha", 0, Open, Hangars.Veteran());
        var enemy = map.SpawnPlayerShip("Bravo", 0, Open + new Vector2(20, 0), Hangars.Veteran(), Faction.Vanta);
        foreach (var attacker in new[] { npc, enemy })
        {
            _events.Log.Clear();
            map.BeginWarp(pilot, Target, 0);
            map.Damage(pilot, 5, attacker, 0);
            Assert.Null(pilot.Warp);
            Assert.Contains($"warp {pilot.Id} broken", _events.Log);
        }

        // Within a tower's ring nothing breaks it.
        pilot.Move = MoveState.Stationary(MapCatalog.Default.Tower(TowerSide.Left).Position, 0);
        map.BeginWarp(pilot, Target, 0);
        map.Damage(pilot, 5, npc, 0);
        Assert.NotNull(pilot.Warp);
    }

    [Fact]
    public void Radiation_breaks_a_warp()
    {
        _pilot.Move = MoveState.Stationary(new Vector2(-100, 700), 0);
        _map.BeginWarp(_pilot, Target, 0);
        Run(0, WorldConfig.RadiationGraceMs + 100);
        Assert.Null(_pilot.Warp);
        Run(WorldConfig.RadiationGraceMs + 150, 10_000);
        Assert.Empty(_events.Warps);
    }

    [Fact]
    public void A_portal_takes_a_little_longer_and_only_a_ship_that_stays_at_it()
    {
        var definition = MapCatalog.Get(105);
        var exit = new WarpTarget(definition.Portal!.Exits[0], null);
        var map = new Map(_events, new Random(1), definition: definition) { SafeZones = true };
        _events.SetOff = map.RemovePlayerShip;
        var pilot = map.SpawnPlayerShip("Alpha", 0, definition.Portal.Position, Hangars.Veteran());
        map.BeginWarp(pilot, exit, 0);
        pilot.Move = MoveState.Stationary(definition.Portal.Position + new Vector2(WorldConfig.ShelterRadius + 5, 0), 0);
        map.Update(TickMs);
        Assert.Null(pilot.Warp);

        pilot.Move = MoveState.Stationary(definition.Portal.Position, 100);
        map.BeginWarp(pilot, exit, 100);
        for (var t = 150L; t < 100 + WarpRules.PortalPrepareMs; t += TickMs) map.Update(t);
        Assert.Empty(_events.Warps);
        map.Update(100 + WarpRules.PortalPrepareMs);
        Assert.Equal((pilot.Id, exit), _events.Warps.Single());
    }

    [Fact]
    public void A_warp_stops_the_ships_fire_and_firing_again_calls_it_off()
    {
        var enemy = Spawn("Bravo", Open + new Vector2(20, 0), Faction.Vanta);
        _map.SelectTarget(_pilot, enemy.Id, 0);
        _map.SetAttacking(_pilot, true, 0);
        Run(0, 200);
        _map.BeginWarp(_pilot, Target, 250);
        Assert.False(_pilot.Fighting);
        Assert.Equal(enemy.Id, _pilot.TargetId); // still locked
        Run(250, 1000);
        Assert.NotNull(_pilot.Warp); // having fired just before does not matter

        _map.SetAttacking(_pilot, true, 1000);
        Run(1050, 10_000);
        Assert.Null(_pilot.Warp);
        Assert.Empty(_events.Warps);
        Assert.Contains($"warp {_pilot.Id} off", _events.Log);
    }

    [Fact]
    public void It_can_be_called_off_and_death_ends_it()
    {
        _map.BeginWarp(_pilot, Target, 0);
        _map.CancelWarp(_pilot);
        Run(0, 7000);
        Assert.Empty(_events.Warps);

        _map.BeginWarp(_pilot, Target, 7000);
        _map.Damage(_pilot, 10_000_000, null, 7000);
        Assert.True(_pilot.IsDead);
        Assert.Null(_pilot.Warp);
        _map.BeginWarp(_pilot, Target, 7050);
        Assert.Null(_pilot.Warp);
    }

    [Fact]
    public void Another_target_starts_the_wait_anew_and_the_same_one_does_not()
    {
        _map.BeginWarp(_pilot, Target, 0);
        Run(0, 3000);
        var other = new WarpTarget(102, TowerSide.Right);
        _map.BeginWarp(_pilot, other, 3000);
        Run(3050, 5000);
        _map.BeginWarp(_pilot, other, 5000);
        Assert.Equal(3000 + WarpRules.OpenPrepareMs, SetsOffAt(5050));
        Assert.Equal(other, _events.Warps.Single().Target);
    }

    [Fact]
    public void A_ship_that_cannot_leave_stays_with_its_warp_called_off()
    {
        _events.SetOff = null; // the other map just closed
        _map.BeginWarp(_pilot, Target, 0);
        Run(0, 6500);
        Assert.Single(_events.Warps);
        Assert.Null(_pilot.Warp);
        Assert.NotNull(_map.Find(_pilot.Id));
        Assert.Equal($"warp {_pilot.Id} off", _events.Log.Last(entry => entry.StartsWith("warp")));
    }

    [Fact]
    public void Nobody_fires_at_or_from_a_tower_or_a_portal()
    {
        var crossing = MapCatalog.Get(MapCatalog.Crossing);
        foreach (var shelter in crossing.Shelters)
        {
            var map = new Map(_events, new Random(1), definition: crossing) { SafeZones = true };
            var inside = map.SpawnPlayerShip("Alpha", 0, shelter + new Vector2(WorldConfig.ShelterRadius - 5, 0), Hangars.Veteran(), Faction.Helion);
            var outside = map.SpawnPlayerShip("Bravo", 0, shelter + new Vector2(WorldConfig.ShelterRadius + 10, 0), Hangars.Veteran(), Faction.Vanta);
            foreach (var (attacker, target) in new[] { (inside, outside), (outside, inside) })
            {
                map.SelectTarget(attacker, target.Id, 0);
                map.SetAttacking(attacker, true, 0);
            }
            for (var t = 0L; t <= 5000; t += TickMs) map.Update(t);
            Assert.Empty(_events.Shots);
        }
    }

    [Fact]
    public void An_npc_leaves_even_the_pilot_that_fired_at_it_once_it_is_at_a_tower()
    {
        var tower = MapCatalog.Default.Tower(TowerSide.Left).Position;
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(700, 500), Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(3), [spawner]) { SafeZones = true };
        map.Update(0);
        var npc = map.AliveShips.Single();
        npc.Move = MoveState.Stationary(tower + new Vector2(120, 0), 0);
        var pilot = map.SpawnPlayerShip("Alpha", 0, tower + new Vector2(80, 0), Hangars.Veteran());
        map.Damage(npc, 1, pilot, 0);
        Assert.Equal(pilot.Id, npc.TargetId);
        pilot.Move = MoveState.Stationary(tower, 0);
        for (var t = 0L; t <= 2000; t += TickMs) map.Update(t);
        Assert.Equal(0, npc.TargetId);
    }
}
