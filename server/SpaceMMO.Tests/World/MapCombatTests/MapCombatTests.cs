using System.Numerics;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapCombatTests
{
    private const int TickMs = 50;

    private readonly RecordingMapEvents _events = new();

    /// <summary>Runs the map tick by tick from <paramref name="fromMs"/> to <paramref name="toMs"/> inclusive.</summary>
    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    /// <summary>Runs until <paramref name="done"/> holds; returns the time it did. Fails after five minutes of game time.</summary>
    private static long RunUntil(Map map, long fromMs, Func<bool> done)
    {
        for (var t = fromMs; t < fromMs + 300_000; t += TickMs)
        {
            map.Update(t);
            if (done()) return t;
        }
        throw new Xunit.Sdk.XunitException("Condition not reached within five minutes of game time.");
    }

    private static void Place(ShipEntity ship, Vector2 position, long nowMs) =>
        ship.Move = MoveState.Stationary(position, nowMs);

    /// <summary>One NPC spawner far from the players, so the test decides who is where.</summary>
    private (Map map, ShipEntity player, ShipEntity npc) PlayerNextTo(ShipType npcType, float distance)
    {
        var spawner = new SpawnerConfig(npcType, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 8000);
        var map = new Map(_events, new Random(3), [spawner]);
        map.Update(0); // fills the spawner
        var npc = map.AliveShips.Single();
        var player = map.SpawnPlayerShip("Alpha", 0);
        Place(player, npc.PositionAt(0) + new Vector2(distance, 0), 0);
        return (map, player, npc);
    }

    private static void Attack(Map map, ShipEntity attacker, ShipEntity target, long nowMs)
    {
        map.SelectTarget(attacker, target.Id, nowMs);
        map.SetAttacking(attacker, true, nowMs);
    }

    [Fact]
    public void Attacking_in_range_fires_once_per_interval_and_damages_the_target()
    {
        var (map, player, npc) = PlayerNextTo(ShipType.Drifter, distance: 30);
        Attack(map, player, npc, 0);

        Run(map, 0, 4999); // shots at 0, 1000, 2000, 3000, 4000

        var shots = _events.Shots.Where(s => s.attacker == player.Id).ToList();
        Assert.Equal(5, shots.Count);
        Assert.Contains(shots, s => s.hit);
        Assert.All(shots.Where(s => !s.hit), s => Assert.Equal(0, s.damage));
        Assert.Equal(npc.Stats.MaxHull + npc.Stats.MaxShield - shots.Sum(s => s.damage), npc.Hull + npc.Shield);
        Assert.Contains($"health {npc.Id}", _events.Log);
    }

    [Fact]
    public void Out_of_range_keeps_attacking_but_does_not_fire()
    {
        var range = ShipCatalog.Get(ShipType.Starter).LaserRange;
        var (map, player, npc) = PlayerNextTo(ShipType.Drifter, distance: range + 10);
        Attack(map, player, npc, 0);

        Run(map, 0, 3000);

        Assert.DoesNotContain(_events.Shots, s => s.attacker == player.Id);
        Assert.True(player.Attacking);
    }

    [Fact]
    public void Attacked_drifter_fights_back()
    {
        var (map, player, npc) = PlayerNextTo(ShipType.Drifter, distance: 30);
        Attack(map, player, npc, 0);

        Run(map, 0, 5000);

        Assert.Equal(player.Id, npc.TargetId);
        Assert.Contains(_events.Shots, s => s.attacker == npc.Id && s.target == player.Id);
    }

    [Fact]
    public void Killing_an_npc_rewards_the_killer_and_a_new_one_spawns_after_the_delay()
    {
        var (map, player, npc) = PlayerNextTo(ShipType.Drifter, distance: 30);
        Attack(map, player, npc, 0);

        var diedAt = RunUntil(map, 0, () => npc.IsDead);

        Assert.Contains($"died {npc.Id} by {player.Id}", _events.Log);
        Assert.Null(map.Find(npc.Id));
        var stats = ShipCatalog.Get(ShipType.Drifter);
        Assert.Contains((player.Id, stats.XpReward, stats.CreditReward), _events.Rewards);

        Run(map, diedAt + TickMs, diedAt + 8000 - TickMs);
        Assert.DoesNotContain(map.AliveShips, s => s.Type == ShipType.Drifter);
        Assert.False(player.Attacking); // the attack stopped when the target died
        Assert.Equal(0, player.TargetId);

        Run(map, diedAt + 8000, diedAt + 8000 + TickMs);
        Assert.Contains(map.AliveShips, s => s.Type == ShipType.Drifter && s.Id != npc.Id);
    }

    [Fact]
    public void Destroyed_player_respawns_at_the_spawn_point_with_full_health()
    {
        var map = new Map(_events, new Random(5));
        var victim = map.SpawnPlayerShip("Victim", 0);
        var killer = map.SpawnPlayerShip("Killer", 0);
        Place(victim, new Vector2(100, 100), 0);
        Place(killer, new Vector2(120, 100), 0);
        Attack(map, killer, victim, 0);

        var diedAt = RunUntil(map, 0, () => victim.IsDead);
        Assert.Empty(_events.Rewards); // no reward for killing players
        Assert.False(killer.Attacking);

        Run(map, diedAt + TickMs, diedAt + WorldConfig.PlayerRespawnDelayMs - TickMs);
        Assert.True(victim.IsDead);

        Run(map, diedAt + WorldConfig.PlayerRespawnDelayMs, diedAt + WorldConfig.PlayerRespawnDelayMs);
        Assert.False(victim.IsDead);
        Assert.Equal(victim.Stats.MaxHull, victim.Hull);
        Assert.Equal(victim.Stats.MaxShield, victim.Shield);
        Assert.True(Vector2.Distance(victim.PositionAt(diedAt), WorldConfig.SpawnCenter) <= WorldConfig.SpawnRadius + 0.001f);
        Assert.Equal(2, _events.Log.Count(e => e == $"spawned {victim.Id}"));
    }

    [Fact]
    public void Shield_waits_after_the_last_hit_then_fills_up()
    {
        var (map, player, npc) = PlayerNextTo(ShipType.Drifter, distance: 30);
        Attack(map, player, npc, 0);

        long lastHitAt = -1;
        var previous = npc.Hull + npc.Shield;
        for (long t = 0; t <= 2500; t += TickMs)
        {
            map.Update(t);
            if (npc.Hull + npc.Shield < previous) lastHitAt = t;
            previous = npc.Hull + npc.Shield;
        }
        Assert.True(lastHitAt >= 0);
        map.SetAttacking(player, false, 2550);

        var shieldAfterFight = npc.Shield;
        Run(map, 2550, lastHitAt + CombatMath.ShieldRegenDelayMs - TickMs);
        Assert.Equal(shieldAfterFight, npc.Shield);

        Run(map, lastHitAt + CombatMath.ShieldRegenDelayMs, lastHitAt + CombatMath.ShieldRegenDelayMs + 2000);
        Assert.True(npc.Shield > shieldAfterFight);
    }

    [Fact]
    public void Aggressive_npc_engages_a_player_in_its_aggro_radius()
    {
        var aggro = ShipCatalog.Get(ShipType.Marauder).AggroRadius;
        var (map, player, marauder) = PlayerNextTo(ShipType.Marauder, distance: aggro - 10);

        Run(map, 0, 1000);

        Assert.Equal(player.Id, marauder.TargetId);
        Assert.True(marauder.Attacking);
    }

    [Fact]
    public void Passive_npc_ignores_a_nearby_player()
    {
        var (map, _, drifter) = PlayerNextTo(ShipType.Drifter, distance: 20);

        Run(map, 0, 3000);

        Assert.Equal(0, drifter.TargetId);
    }

    [Fact]
    public void Invalid_targets_are_refused()
    {
        var map = new Map(_events, new Random(1));
        var ship = map.SpawnPlayerShip("Alpha", 0);

        map.SelectTarget(ship, ship.Id, 0);
        Assert.Equal(0, ship.TargetId);

        map.SelectTarget(ship, 999, 0);
        Assert.Equal(0, ship.TargetId);

        map.SetAttacking(ship, true, 0);
        Assert.False(ship.Attacking);
    }
}
