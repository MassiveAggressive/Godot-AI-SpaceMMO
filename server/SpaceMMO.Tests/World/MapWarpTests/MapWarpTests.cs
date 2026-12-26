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
    private static readonly TowerDefinition Target = MapCatalog.Get(103).Tower(TowerSide.Left);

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
    public void Every_hit_by_an_enemy_player_adds_a_second_up_to_twelve_in_all()
    {
        var enemy = Spawn("Bravo", Open + new Vector2(20, 0), Faction.Vanta);
        _map.BeginWarp(_pilot, Target, 0);
        _map.Damage(_pilot, 1, enemy, 100);
        Assert.Equal(WarpRules.OpenPrepareMs + WarpRules.HitDelayMs, _pilot.Warp!.EndsMs);
        for (var i = 0; i < 20; i++) _map.Damage(_pilot, 1, enemy, 200);
        Assert.Equal(WarpRules.MaxOpenPrepareMs, SetsOffAt(200));
    }

    [Fact]
    public void Npcs_neither_stop_nor_delay_a_warp()
    {
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(3), [spawner]);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var pilot = map.SpawnPlayerShip("Alpha", 0, npc.PositionAt(0) + new Vector2(20, 0), Hangars.Veteran());
        map.BeginWarp(pilot, Target, 0);
        map.Damage(pilot, 5, npc, 0);
        Assert.Equal(WarpRules.OpenPrepareMs, pilot.Warp!.EndsMs);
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
    public void Another_target_on_the_way_does_not_start_the_wait_again()
    {
        _map.BeginWarp(_pilot, Target, 0);
        Run(0, 3000);
        var other = MapCatalog.Get(102).Tower(TowerSide.Right);
        _map.BeginWarp(_pilot, other, 3000);
        Assert.Equal(WarpRules.OpenPrepareMs, SetsOffAt(3050));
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
