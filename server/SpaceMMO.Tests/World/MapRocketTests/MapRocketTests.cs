using System.Numerics;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapRocketTests
{
    private const int TickMs = 50;

    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    /// <summary>A map with a Spartakus (lots of hull) and a player 50 m from it, in rocket range, firing at it with lasers and rockets.</summary>
    /// <param name="sure">The pilot's rockets never miss so hits can be counted.</param>
    private (Map map, ShipEntity player, ShipEntity npc) Setup(HangarState hangar, bool sure = true)
    {
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 60_000);
        var map = new Map(_events, new Random(5), [spawner]) { RocketHitChance = sure ? 1f : 0.85f };
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(50, 0), 0);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        map.SetRocketAttack(player, true, 0);
        return (map, player, npc);
    }

    /// <summary>A hangar of the Lancer (5 weapon slots, the starter's lasers in the station) with launchers and R-1 rockets.</summary>
    private static HangarState WithLaunchers(int rockets, params ItemType[] launchers)
    {
        var hangar = Hangars.Veteran(credits: 10_000_000).Without(SkillType.QuickLoading, SkillType.Guidance);
        HangarRules.UnequipAll(hangar); // lasers a test may put on the Lancer
        HangarRules.BuyShip(hangar, ShipType.Lancer);
        HangarRules.ActivateShip(hangar, ShipType.Lancer);
        foreach (var launcher in launchers)
        {
            HangarRules.BuyItem(hangar, launcher);
            Assert.True(HangarRules.Equip(hangar, hangar.Items[^1].Id).Ok);
        }
        if (rockets > 0) HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, rockets);
        return hangar;
    }

    /// <summary>What a rocket does from the plain launcher, in the pilot's hands.</summary>
    private static int Strength(HangarState hangar, AmmoType rocket) =>
        (int)MathF.Round(LoadoutMath.RocketDamage(hangar, rocket, ItemType.RocketLauncher1));

    private static HangarState WithLauncher(ItemType launcher, int rockets) => WithLaunchers(rockets, launcher);

    [Fact]
    public void Without_accuracy_some_rockets_miss()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 200);
        var (map, player, npc) = Setup(hangar, sure: false);
        npc.Hull = 100_000_000; // neither goes down meanwhile
        player.Hull = 100_000_000;
        Run(map, TickMs, 300_000);
        var hits = _events.RocketHits.Where(hit => hit.attacker == player.Id).ToList();
        Assert.True(hits.Count >= 20, $"{hits.Count} rockets");
        Assert.Contains(hits, hit => hit.damage == 0); // a miss
        Assert.Contains(hits, hit => hit.damage > 0);
    }

    [Fact]
    public void Launchers_fire_another_kind_of_rocket_when_the_selected_one_is_out()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 0);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket3, 1, intoHold: true);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket2, 1, intoHold: true);
        Assert.Equal(AmmoType.Rocket1, hangar.SelectedRocket);
        var (map, player, _) = Setup(hangar);

        Run(map, 0, 8000);

        Assert.Equal(2, _events.Rockets.Count(r => r.attacker == player.Id));
        Assert.Equal(
            [Strength(hangar, AmmoType.Rocket2), Strength(hangar, AmmoType.Rocket3)],
            _events.RocketHits.Where(h => h.attacker == player.Id).Select(h => h.damage));
        Assert.Equal(0, hangar.AmmoCount(AmmoType.Rocket2) + hangar.AmmoCount(AmmoType.Rocket3));
    }

    [Fact]
    public void Rocket_launcher_fires_one_guided_rocket_per_reload_and_it_hits()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 3);
        var (map, player, npc) = Setup(hangar);

        Run(map, 0, 8000); // fires at 0, 3000 and 6000; each flies 50 m in under a second

        Assert.Equal(3, _events.Rockets.Count(r => r.attacker == player.Id && r.count == 1));
        Assert.Equal(3, _events.RocketHits.Count(h => h.attacker == player.Id && h.target == npc.Id));
        Assert.All(_events.RocketHits, h => Assert.Equal(Strength(hangar, AmmoType.Rocket1), h.damage));
        Assert.Equal(0, hangar.AmmoCount(AmmoType.Rocket1));
        Assert.Equal(0, map.RocketsInFlight);
        Assert.Contains($"ammo {player.Id} {AmmoType.Rocket1}", _events.Log);
    }

    [Fact]
    public void Launchers_load_together_and_fire_all_at_once()
    {
        // Two fast launchers wait for the slow one (3 s).
        var hangar = WithLaunchers(10, ItemType.RocketLauncher2, ItemType.RocketLauncher1, ItemType.RocketLauncher2);
        var (map, player, _) = Setup(hangar);
        Assert.Empty(_events.Rockets);

        Run(map, 0, 2950); // loaded from the start: the first three go at once
        Assert.Equal([(player.Id, 3)], _events.Rockets.Select(r => (r.attacker, r.count)).ToList());
        Assert.Equal(3, _events.RocketHits.Count);
        Assert.Equal(3000, _events.Launchers[^1].ReloadMs);
        Assert.Equal([3000L, 3000L, 3000L], _events.Launchers[^1].Launchers!.Select(launcher => launcher.ReadyMs));

        Run(map, 3000, 8950);
        Assert.Equal([3, 3], _events.Rockets.Skip(1).Select(r => r.count).ToList());

        Run(map, 9000, 12_000); // one rocket left: one launcher fires
        Assert.Equal(1, _events.Rockets[^1].count);
        Assert.Equal(0, hangar.AmmoCount(AmmoType.Rocket1));
        Assert.Equal(4, _events.Rockets.Count);
    }

    [Fact]
    public void Each_rocket_is_as_strong_as_the_mastery_of_its_launcher()
    {
        var hangar = WithLaunchers(2, ItemType.RocketLauncher1, ItemType.RocketLauncher2);
        hangar.Skills.Mastery[ItemType.RocketLauncher2] = Mastery.XpFor(5);
        var (map, _, _) = Setup(hangar);
        Run(map, 0, 2000);
        var damage = AmmoCatalog.Get(AmmoType.Rocket1).Damage * hangar.Bonus(BonusKind.RocketDamage);
        Assert.Equal([(int)MathF.Round(damage), (int)MathF.Round(damage * 1.2f)],
            _events.RocketHits.Select(h => h.damage).Order().ToList());
        Assert.Equal([ItemType.RocketLauncher1, ItemType.RocketLauncher2], hangar.Skills.Mastery.Keys.Order()); // each learns by its own hit
    }

    [Fact]
    public void Launchers_wait_without_rockets()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 0);
        var (map, _, _) = Setup(hangar);
        Run(map, 0, 5000);
        Assert.Empty(_events.Rockets);
    }

    [Fact]
    public void Rockets_do_not_join_the_lasers_by_themselves()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 10);
        var (map, player, _) = Setup(hangar);
        map.SetRocketAttack(player, false, 0);
        Assert.True(player.Attacking);
        Run(map, 0, 7000);
        Assert.Empty(_events.Rockets);
        Assert.Equal(10, hangar.AmmoCount(AmmoType.Rocket1));

        map.SetRocketAttack(player, true, 7050); // loaded all along
        map.Update(7050);
        Assert.Single(_events.Rockets);
    }

    [Fact]
    public void Launchers_fire_only_while_the_ship_attacks()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 5);
        var (map, player, _) = Setup(hangar);
        map.SetAttacking(player, false, 0);
        Run(map, 0, 5000);
        Assert.Empty(_events.Rockets);
        map.SetRocketAttack(player, true, 5000);
        map.Update(5050); // loaded all along
        Assert.Single(_events.Rockets);
    }

    [Fact]
    public void Rockets_alone_attack_until_they_are_stopped()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 10);
        HangarRules.Equip(hangar, hangar.Items[0].Id); // a laser that keeps quiet
        var (map, player, npc) = Setup(hangar);
        npc.Hull = 100_000_000;
        map.SetAttacking(player, false, 0);
        map.SetRocketAttack(player, true, 0);
        Assert.True(player.RocketAttack);
        Assert.False(player.Attacking);
        Run(map, 0, 3500);
        Assert.Equal(2, _events.Rockets.Count);
        Assert.DoesNotContain(_events.Shots, shot => shot.attacker == player.Id);
        Assert.Equal(player.Id, npc.TargetId); // a rocket is an attack like any other

        map.SetRocketAttack(player, false, 3500);
        Run(map, 3550, 9000);
        Assert.Equal(2, _events.Rockets.Count);
    }

    [Fact]
    public void A_rocket_attack_needs_a_launcher_a_rocket_and_a_target_and_ends_without_them()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 0);
        var (map, player, npc) = Setup(hangar);
        map.SetAttacking(player, false, 0);
        map.SetRocketAttack(player, true, 0);
        Assert.False(player.RocketAttack); // no rockets

        HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, 1);
        map.SelectTarget(player, 0, 0);
        map.SetRocketAttack(player, true, 0);
        Assert.False(player.RocketAttack); // no target

        map.SelectTarget(player, npc.Id, 0);
        map.SetRocketAttack(player, true, 0);
        Assert.True(player.RocketAttack);
        map.Update(0);
        Assert.Single(_events.Rockets);
        Assert.False(player.RocketAttack); // that was the last one

        HangarRules.Unequip(hangar, hangar.Items[^1].Id);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, 1);
        map.SetRocketAttack(player, true, 50);
        Assert.False(player.RocketAttack); // no launcher
    }

    [Fact]
    public void Ceasing_fire_or_another_target_stops_the_rockets_too()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 10);
        var (map, player, _) = Setup(hangar);
        map.SetRocketAttack(player, true, 0);
        Assert.True(player is { Attacking: true, RocketAttack: true });
        map.SetAttacking(player, false, 0);
        Assert.False(player.Fighting);

        map.SetRocketAttack(player, true, 0);
        map.SelectTarget(player, 0, 0);
        Assert.False(player.Fighting);
    }

    [Fact]
    public void The_rockets_of_a_salvo_leave_one_after_another_from_where_the_ship_is_then()
    {
        var hangar = WithLaunchers(3, ItemType.RocketLauncher1, ItemType.RocketLauncher1, ItemType.RocketLauncher1);
        var (map, player, npc) = Setup(hangar);
        npc.Hull = 100_000_000;
        var start = player.PositionAt(0);
        // Straight away from the target, very fast: a rocket that leaves later has farther to fly than the gap alone.
        player.Move = new MoveState(start, start + new Vector2(5000, 0), 1000f, 0);
        map.Update(0);
        Assert.Equal(3, map.RocketsInFlight);
        for (var t = 10; t <= 150; t += 10) map.Update(t);
        var places = map.RocketPlaces.OrderBy(place => place.LaunchedMs).ToList();
        Assert.Equal([0L, 60, 120], places.Select(place => place.LaunchedMs));
        foreach (var (launchedMs, position) in places)
        {
            var flown = CombatMath.RocketSpeed * (150 - launchedMs) / 1000f;
            Assert.InRange(Vector2.Distance(position, player.PositionAt(launchedMs)), 0f, flown + 0.01f);
        }
    }

    [Fact]
    public void Rockets_go_on_when_the_laser_ammunition_is_out()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 2);
        HangarRules.Equip(hangar, hangar.Items[0].Id);
        hangar.Ammo.Remove(AmmoType.Standard);
        var (map, player, _) = Setup(hangar);
        Run(map, 0, 3500);
        Assert.Equal(2, _events.Rockets.Count);
        Assert.Empty(_events.Shots.Where(shot => shot.attacker == player.Id));

        Run(map, 3550, 6000); // nothing left to fire: the attack ends
        Assert.False(player.Attacking);
    }

    [Fact]
    public void Choosing_other_rockets_loads_the_launchers_again_from_the_start()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 10);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket2, 10, intoHold: true);
        var (map, player, _) = Setup(hangar);
        map.SetRocketAttack(player, false, 0);
        Run(map, 0, 1600);
        Assert.Equal(0, player.NextRocketMs);

        hangar.SelectedRocket = AmmoType.Rocket2;
        map.Update(1650);
        Assert.Equal(1650 + ItemCatalog.Get(ItemType.RocketLauncher1).ReloadMs, player.NextRocketMs);
    }

    [Fact]
    public void Rockets_follow_a_target_that_flies_away()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 1);
        var (map, player, npc) = Setup(hangar);
        map.Update(0); // fired
        npc.Move = new MoveState(npc.PositionAt(0), npc.PositionAt(0) + new Vector2(-2000, 0), 26f, 0);
        Run(map, 50, 3000);
        Assert.Single(_events.RocketHits);
    }
}
