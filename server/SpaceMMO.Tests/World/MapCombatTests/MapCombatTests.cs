using System.Numerics;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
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
        var (map, player, npc) = PlayerNextTo(ShipType.Ikarus, distance: 30);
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
        var (map, player, npc) = PlayerNextTo(ShipType.Ikarus, distance: range + 10);
        Attack(map, player, npc, 0);

        Run(map, 0, 3000);

        Assert.DoesNotContain(_events.Shots, s => s.attacker == player.Id);
        Assert.True(player.Attacking);
    }

    [Fact]
    public void Attacked_ikarus_fights_back()
    {
        var (map, player, npc) = PlayerNextTo(ShipType.Ikarus, distance: 30);
        Attack(map, player, npc, 0);

        Run(map, 0, 5000);

        Assert.Equal(player.Id, npc.TargetId);
        Assert.Contains(_events.Shots, s => s.attacker == npc.Id && s.target == player.Id);
    }

    [Fact]
    public void Killing_an_npc_rewards_the_killer_and_a_new_one_spawns_after_the_delay()
    {
        var (map, player, npc) = PlayerNextTo(ShipType.Ikarus, distance: 30);
        Attack(map, player, npc, 0);

        var diedAt = RunUntil(map, 0, () => npc.IsDead);

        Assert.Contains($"died {npc.Id} by {player.Id}", _events.Log);
        Assert.Null(map.Find(npc.Id));
        var stats = ShipCatalog.Get(ShipType.Ikarus);
        Assert.Contains((player.Id, stats.XpReward, stats.CreditReward), _events.Rewards);

        Run(map, diedAt + TickMs, diedAt + 8000 - TickMs);
        Assert.DoesNotContain(map.AliveShips, s => s.Type == ShipType.Ikarus);
        Assert.False(player.Attacking); // the attack stopped when the target died
        Assert.Equal(0, player.TargetId);

        Run(map, diedAt + 8000, diedAt + 8000 + TickMs);
        Assert.Contains(map.AliveShips, s => s.Type == ShipType.Ikarus && s.Id != npc.Id);
    }

    [Fact]
    public void Destroyed_player_respawns_at_the_spawn_point_with_full_health()
    {
        // A map with a station where players of different factions may fight.
        var map = new Map(_events, new Random(5), definition: MapCatalog.Default with { PvpAllowed = true });
        var victim = map.SpawnPlayerShip("Victim", 0, faction: Faction.Helion);
        var killer = map.SpawnPlayerShip("Killer", 0, faction: Faction.Vanta);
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
        Assert.True(Vector2.Distance(victim.PositionAt(diedAt), MapCatalog.Default.Center) <= WorldConfig.SpawnRadius + 0.001f);
        Assert.Equal(2, _events.Log.Count(e => e == $"spawned {victim.Id}"));
    }

    [Fact]
    public void Shield_waits_after_the_last_hit_then_fills_up()
    {
        var (map, player, npc) = PlayerNextTo(ShipType.Ikarus, distance: 30);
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
        var aggro = ShipCatalog.Get(ShipType.Spartakus).AggroRadius;
        var (map, player, spartakus) = PlayerNextTo(ShipType.Spartakus, distance: aggro - 10);

        Run(map, 0, 1000);
        Assert.Equal(player.Id, spartakus.TargetId);
        Assert.False(spartakus.Attacking); // not at once: it takes a moment to react
        Assert.Empty(_events.Shots);

        Run(map, 1050, NpcBrain.AggroReactionMs.Max + 600);
        Assert.True(spartakus.Attacking);
    }

    [Fact]
    public void An_npc_closes_in_straight_then_takes_a_place_on_the_ring()
    {
        var aggro = ShipCatalog.Get(ShipType.Spartakus).AggroRadius;
        var (map, player, spartakus) = PlayerNextTo(ShipType.Spartakus, distance: aggro - 5);
        var range = ShipCatalog.Get(ShipType.Spartakus).LaserRange;
        var from = Vector2.Normalize(spartakus.PositionAt(0) - player.PositionAt(0));
        var t = 0L;
        for (; t <= 20_000; t += TickMs)
        {
            map.Update(t);
            var offset = spartakus.PositionAt(t) - player.PositionAt(t);
            if (offset.Length() <= range * 0.8f) break;
            // Straight in, from the side it came from: never round the player.
            Assert.True(Vector2.Dot(Vector2.Normalize(offset), from) > 0.97f, $"off the line at {t} ms");
        }
        Assert.True(t < 10_000, "it took too long to close in");
        Run(map, t + TickMs, t + 8000);
        Assert.InRange(Vector2.Distance(spartakus.PositionAt(t + 8000), player.PositionAt(t + 8000)), 1f, range);
    }

    [Fact]
    public void An_npc_looks_where_its_fleeing_target_went_only_once_a_second()
    {
        var aggro = ShipCatalog.Get(ShipType.Spartakus).AggroRadius;
        var (map, player, spartakus) = PlayerNextTo(ShipType.Spartakus, distance: aggro - 5);
        Run(map, 0, 12_000); // closed in and settled on the ring
        map.MoveTo(player, player.PositionAt(12_000) + new Vector2(-400, 0), 12_000); // flees
        var turns = new List<long>();
        var heading = spartakus.Move.To;
        for (var t = 12_050L; t <= 18_000; t += TickMs)
        {
            map.Update(t);
            if (spartakus.Move.To == heading) continue;
            heading = spartakus.Move.To;
            turns.Add(t);
        }
        Assert.NotEmpty(turns);
        for (var i = 1; i < turns.Count; i++)
            Assert.True(turns[i] - turns[i - 1] >= NpcBrain.ChaseCheckMs, $"turned at {turns[i - 1]} and {turns[i]}");
    }

    [Fact]
    public void A_pack_spreads_around_its_target_within_its_short_range()
    {
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(1000, 600), Radius: 40, Count: 6, RespawnDelayMs: 8000);
        var map = new Map(_events, new Random(7), [spawner]);
        map.Update(0);
        var player = map.SpawnPlayerShip("Alpha", 0);
        Place(player, new Vector2(1000, 600), 0);
        player.Stats = player.Stats with { MaxHull = 100_000_000 }; // outlives six of them
        player.Hull = player.Stats.MaxHull;
        Run(map, 0, 20_000);

        var range = ShipCatalog.Get(ShipType.Spartakus).LaserRange;
        var npcs = map.AliveShips.Where(ship => ship.Kind == EntityKind.Npc).ToList();
        Assert.All(npcs, npc => Assert.InRange(Vector2.Distance(npc.PositionAt(20_000), player.PositionAt(20_000)), 1f, range));
        // Spread out: no two of them on the same spot.
        for (var i = 0; i < npcs.Count; i++)
        for (var j = i + 1; j < npcs.Count; j++)
            Assert.True(Vector2.Distance(npcs[i].PositionAt(20_000), npcs[j].PositionAt(20_000)) > 1f,
                string.Join(" ", npcs.Select(n => n.PositionAt(20_000) - player.PositionAt(20_000))));
    }

    /// <summary>
    /// A Spartakus within its aggro radius of the default map's left tower (put there: it would not roam so close), and
    /// a player at that tower.
    /// </summary>
    private (Map map, ShipEntity player, ShipEntity npc) PlayerAtTowerNextTo(float distance)
    {
        var tower = MapCatalog.Default.Towers[0].Position;
        var towardCentre = Vector2.Normalize(MapCatalog.Default.StationPosition - tower);
        var spawner = new SpawnerConfig(ShipType.Spartakus, tower + towardCentre * distance, Radius: 1, Count: 1, RespawnDelayMs: 8000);
        var map = new Map(_events, new Random(3), [spawner]);
        map.Update(0);
        var npc = map.AliveShips.Single();
        Place(npc, tower + towardCentre * distance, 0);
        var player = map.SpawnPlayerShip("Alpha", 0);
        Place(player, tower, 0);
        return (map, player, npc);
    }

    /// <summary>An Ikarus on a wide map that the only player hit once, at time 0.</summary>
    private (Map Map, ShipEntity Npc, ShipEntity Player, Vector2 Home) HitOnce()
    {
        var home = new Vector2(1000, 300);
        var map = new Map(_events, new Random(4), [new SpawnerConfig(ShipType.Ikarus, home, Radius: 1, Count: 1, RespawnDelayMs: 600_000)], MapCatalog.Default);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: Hangars.Veteran());
        Place(player, home + new Vector2(100, 0), 0);
        map.Damage(npc, 1, player, 0);
        Assert.Equal(player.Id, npc.TargetId);
        return (map, npc, player, home);
    }

    [Fact]
    public void Npc_follows_its_target_across_the_map_without_either_firing()
    {
        // From one side of a wide map to the other, the player always out of its laser range but in its sight.
        var definition = MapCatalog.Get(501);
        var home = definition.At(new Vector2(0.22f, 0.5f));
        var map = new Map(_events, new Random(4), [new SpawnerConfig(ShipType.Korsar, home, Radius: 1, Count: 1, RespawnDelayMs: 600_000)], definition);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: Hangars.Veteran());
        Place(player, home + new Vector2(100, 0), 0);
        map.Damage(npc, 1, player, 0);
        var t = 50L;
        for (; npc.PositionAt(t).X < definition.Width * 0.75f; t += TickMs)
        {
            Assert.True(t < 120_000, "it did not get across");
            Place(player, npc.PositionAt(t) + new Vector2(100, 0), t);
            map.Update(t);
            Assert.Equal(player.Id, npc.TargetId);
        }
        Assert.DoesNotContain(_events.Shots, shot => shot.attacker == npc.Id);
        Assert.True(t > 2 * NpcBrain.ShelterWaitMs); // no wait for a shot ends the chase
    }

    [Fact]
    public void Npc_leaves_a_target_out_of_its_sight_and_flies_home()
    {
        var (map, npc, player, home) = HitOnce();
        Run(map, 50, 2000);
        Place(player, npc.PositionAt(2000) + new Vector2(NpcBrain.SightDistance - 10, 0), 2050);
        Run(map, 2050, 2600);
        Assert.Equal(player.Id, npc.TargetId); // still in sight

        Place(player, npc.PositionAt(2600) + new Vector2(NpcBrain.SightDistance + 30, 0), 2650);
        Run(map, 2650, 3200);
        Assert.Equal(0, npc.TargetId);
        Assert.False(npc.Attacking);
        Assert.True(Vector2.Distance(npc.Move.To, home) <= 1.01f);
    }

    [Fact]
    public void Npc_goes_on_as_long_as_it_can_fire()
    {
        var (map, npc, player, _) = HitOnce();
        for (long t = 50; t <= 40_000; t += 50) map.Update(t); // the player stays where it is and does nothing
        Assert.False(player.IsDead);
        Assert.Equal(player.Id, npc.TargetId);
        Assert.True(npc.Attacking);
    }

    [Fact]
    public void Npcs_appear_and_roam_away_from_the_towers()
    {
        var tower = MapCatalog.Default.Towers[0].Position;
        var spawner = new SpawnerConfig(ShipType.Ikarus, tower, Radius: 200, Count: 20, RespawnDelayMs: 8000);
        var map = new Map(_events, new Random(4), [spawner]);
        for (var t = 0L; t <= 60_000; t += 500)
        {
            map.Update(t);
            Assert.All(map.AliveShips, npc =>
                Assert.True(Vector2.Distance(npc.Move.To, tower) >= NpcSpawner.ShelterClearance - 0.1f));
        }
    }

    [Fact]
    public void Aggressive_npc_leaves_a_player_at_a_tower_alone()
    {
        var aggro = ShipCatalog.Get(ShipType.Spartakus).AggroRadius;
        var (map, player, spartakus) = PlayerAtTowerNextTo(aggro - 10);

        Run(map, 0, 5000);

        Assert.Equal(0, spartakus.TargetId);
        Assert.Equal(player.Stats.MaxHull, player.Hull);
    }

    [Fact]
    public void Aggressive_npc_drops_a_target_that_reaches_a_tower_without_firing()
    {
        var aggro = ShipCatalog.Get(ShipType.Spartakus).AggroRadius;
        var (map, player, spartakus) = PlayerAtTowerNextTo(aggro - 10);
        var tower = player.PositionAt(0);
        Place(player, tower + Vector2.Normalize(spartakus.PositionAt(0) - tower) * (NpcBrain.ShelterEdge + 10), 0); // out of its shelter
        Run(map, 0, 1000);
        Assert.Equal(player.Id, spartakus.TargetId);

        Place(player, tower, 1000);
        Run(map, 1050, 3000);

        Assert.Equal(0, spartakus.TargetId);
    }

    [Fact]
    public void Npc_chasing_a_player_who_did_not_fire_stays_away_from_the_tower()
    {
        var (map, player, spartakus) = PlayerAtTowerNextTo(150);
        var tower = player.PositionAt(0);
        var outward = Vector2.Normalize(spartakus.PositionAt(0) - tower);
        // The player's way along the shelter's edge keeps out of it (the chords' middles too).
        var side = new Vector2(-outward.Y, outward.X);
        Place(player, tower + outward * 100, 0); // the spartakus goes for it
        Run(map, 0, 1000);
        Assert.Equal(player.Id, spartakus.TargetId);

        // The player flies around the tower, just out of its shelter: the spartakus would follow into its ring.
        map.MoveTo(player, tower + Vector2.Normalize(outward + side) * (NpcBrain.ShelterEdge + 20), 1000);
        for (var t = 1000L; t <= 15_000; t += TickMs)
        {
            if (t == 5000) map.MoveTo(player, tower + side * (NpcBrain.ShelterEdge + 15), t);
            map.Update(t);
            Assert.True(Vector2.Distance(spartakus.PositionAt(t), tower) >= NpcBrain.ShelterKeepOut - 5);
        }
        Assert.Equal(player.Id, spartakus.TargetId); // still after it, from outside
    }

    [Fact]
    public void Npc_leaves_a_player_who_did_not_fire_once_it_is_close_to_the_tower_and_cannot_hit_it_there()
    {
        var (map, player, spartakus) = PlayerAtTowerNextTo(150);
        var tower = player.PositionAt(0);
        var outward = Vector2.Normalize(spartakus.PositionAt(0) - tower);
        Place(player, tower + outward * 100, 0);
        Run(map, 0, 1000);
        Assert.Equal(player.Id, spartakus.TargetId);

        // Outside the tower's safe zone, but in its shelter.
        map.MoveTo(player, tower + outward * (NpcBrain.ShelterEdge - 5), 1000);
        Run(map, 1000, 4000);
        Assert.Equal(0, spartakus.TargetId);
        var hull = player.Hull + player.Shield;
        Run(map, 4050, 15_000);
        Assert.True(player.Hull + player.Shield >= hull); // only repaired since
        Assert.Equal(0, spartakus.TargetId); // nor picked again there
    }

    [Fact]
    public void Npc_the_player_fired_at_may_follow_it_to_the_tower()
    {
        var aggro = ShipCatalog.Get(ShipType.Spartakus).AggroRadius;
        var (map, player, spartakus) = PlayerAtTowerNextTo(NpcBrain.ShelterKeepOut + 10);
        var tower = player.PositionAt(0);
        // Just beyond the tower, still in the NPC's sight: its way to the player leads past it.
        Place(player, tower - Vector2.Normalize(spartakus.PositionAt(0) - tower) * 5, 0);
        player.Stats = player.Stats with { LaserRange = 300 };
        Attack(map, player, spartakus, 0);

        var closest = float.MaxValue;
        for (var t = 0L; t <= 10_000; t += TickMs)
        {
            map.Update(t);
            closest = Math.Min(closest, Vector2.Distance(spartakus.PositionAt(t), tower));
        }
        Assert.True(closest < NpcBrain.ShelterKeepOut - 5f);
    }

    [Fact]
    public void Npc_fired_at_from_a_tower_fights_back()
    {
        var aggro = ShipCatalog.Get(ShipType.Spartakus).AggroRadius;
        var (map, player, spartakus) = PlayerAtTowerNextTo(aggro - 10);
        player.Stats = player.Stats with { LaserRange = aggro + 50 };
        Attack(map, player, spartakus, 0);

        Run(map, 0, 5000);

        Assert.Equal(player.Id, spartakus.TargetId);
        Assert.True(spartakus.Attacking);
    }

    [Fact]
    public void Passive_npc_ignores_a_nearby_player()
    {
        var (map, _, ikarus) = PlayerNextTo(ShipType.Ikarus, distance: 20);

        Run(map, 0, 3000);

        Assert.Equal(0, ikarus.TargetId);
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

    [Fact]
    public void Players_fight_players_of_other_factions_everywhere()
    {
        foreach (var (definition, attackerFaction, allowed) in new[]
                 {
                     (MapCatalog.Default, Faction.Vanta, true), // even on a home map, outside its safe zone
                     (MapCatalog.Get(MapCatalog.Crossing), Faction.Helion, false), // same faction
                     (MapCatalog.Get(MapCatalog.Crossing), Faction.Vanta, true),
                 })
        {
            var map = new Map(new RecordingMapEvents(), new Random(1), definition: definition);
            var victim = map.SpawnPlayerShip("Victim", 0, faction: Faction.Helion);
            var attacker = map.SpawnPlayerShip("Attacker", 0, faction: attackerFaction);
            Place(victim, new Vector2(500, 300), 0);
            Place(attacker, new Vector2(520, 300), 0);

            Attack(map, attacker, victim, 0);
            Assert.Equal(allowed, attacker.Attacking);
            Run(map, 0, 3000);
            Assert.Equal(allowed, victim.Hull < victim.Stats.MaxHull);
        }
    }

    [Fact]
    public void Player_destroyed_on_a_map_without_station_is_left_to_the_server()
    {
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(1000, 600), Radius: 1, Count: 1,
            RespawnDelayMs: 60_000);
        var map = new Map(_events, new Random(2), [spawner], MapCatalog.Get(MapCatalog.Crossing));
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: new Shared.Economy.HangarState());
        Place(player, npc.PositionAt(0) + new Vector2(30, 0), 0); // no equipment: no shield, no lasers

        var diedAt = RunUntil(map, 0, () => player.IsDead);
        Run(map, diedAt + TickMs, diedAt + WorldConfig.PlayerRespawnDelayMs + TickMs);
        Assert.True(player.IsDead); // not brought back here
        Assert.Contains($"respawn due {player.Id}", _events.Log);

        map.Respawn(player, diedAt + WorldConfig.PlayerRespawnDelayMs + 2 * TickMs); // the server's fallback
        Assert.False(player.IsDead);
        Assert.Equal(player.Stats.MaxHull, player.Hull);
    }

    [Fact]
    public void Maps_of_one_server_share_entity_ids()
    {
        var ids = new EntityIdSource();
        var a = new Map(_events, ids: ids, definition: MapCatalog.Default);
        var b = new Map(_events, ids: ids, definition: MapCatalog.Get(MapCatalog.Crossing));
        var first = a.SpawnPlayerShip("Alpha", 0);
        var second = b.SpawnPlayerShip("Bravo", 0);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Jump_keeps_hull_and_shield_within_the_ship_maximums()
    {
        var map = new Map(_events);
        var ship = map.SpawnPlayerShip("Alpha", 0, health: (1500, 99_999));
        Assert.Equal(1500, ship.Hull);
        Assert.Equal(ship.Stats.MaxShield, ship.Shield);
    }

    [Fact]
    public void Destroyed_player_loses_its_ship_at_once_and_respawns_in_the_one_left()
    {
        var map = new Map(_events, new Random(5), definition: MapCatalog.Default with { PvpAllowed = true });
        var hangar = Hangars.Veteran(credits: 10_000_000);
        Shared.Economy.HangarRules.BuyShip(hangar, ShipType.Lancer);
        Shared.Economy.HangarRules.ActivateShip(hangar, ShipType.Lancer);
        var victim = map.SpawnPlayerShip("Victim", 0, hangar: hangar, faction: Faction.Helion);
        var killer = map.SpawnPlayerShip("Killer", 0, faction: Faction.Vanta);
        Place(victim, new Vector2(100, 100), 0);
        Place(killer, new Vector2(120, 100), 0);
        victim.Hull = 1;
        victim.Shield = 0;
        Attack(map, killer, victim, 0);

        var diedAt = RunUntil(map, 0, () => victim.IsDead);
        Assert.Single(_events.Log, entry => entry == $"ship lost {victim.Id} death:Lancer");
        Assert.Equal([ShipType.Starter], hangar.Ships.Select(owned => owned.Type)); // before it is back: leaving now does not help
        Assert.Equal([ShipType.Starter], killer.Hangar!.Ships.Select(owned => owned.Type)); // the winner keeps its own
        Assert.DoesNotContain(_events.Log, entry => entry.StartsWith($"ship lost {killer.Id}"));

        Run(map, diedAt + TickMs, diedAt + WorldConfig.PlayerRespawnDelayMs);
        Assert.False(victim.IsDead);
        Assert.Equal(ShipType.Starter, victim.Type);
        Assert.Equal(Shared.Economy.LoadoutMath.Compute(hangar), victim.Stats);
        Assert.Equal(victim.Stats.MaxHull, victim.Hull);
    }
}
