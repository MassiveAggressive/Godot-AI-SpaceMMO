using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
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

    /// <summary>A map with a Marauder (lots of hull) and a player 50 m from it, in rocket range, firing at it.</summary>
    private (Map map, ShipEntity player, ShipEntity npc) Setup(HangarState hangar)
    {
        var spawner = new SpawnerConfig(ShipType.Marauder, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 60_000);
        var map = new Map(_events, new Random(5), [spawner]);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(50, 0), 0);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        return (map, player, npc);
    }

    private static HangarState WithLauncher(ItemType launcher, int rockets)
    {
        var hangar = HangarState.CreateStarter(credits: 1_000_000);
        HangarRules.BuyItem(hangar, launcher);
        HangarRules.Equip(hangar, hangar.Items.Last().Id, 1);
        if (rockets > 0) HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, rockets);
        return hangar;
    }

    [Fact]
    public void Launchers_fire_another_kind_of_rocket_when_the_selected_one_is_out()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 0);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket3, 1);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket2, 1);
        Assert.Equal(AmmoType.Rocket1, hangar.SelectedRocket);
        var (map, player, _) = Setup(hangar);

        Run(map, 0, 8000);

        Assert.Equal(2, _events.Rockets.Count(r => r.attacker == player.Id));
        Assert.Equal(
            [AmmoCatalog.Get(AmmoType.Rocket2).Damage, AmmoCatalog.Get(AmmoType.Rocket3).Damage],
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
        Assert.All(_events.RocketHits, h => Assert.Equal(AmmoCatalog.Get(AmmoType.Rocket1).Damage, h.damage));
        Assert.Equal(0, hangar.AmmoCount(AmmoType.Rocket1));
        Assert.Equal(0, map.RocketsInFlight);
        Assert.Contains($"ammo {player.Id} {AmmoType.Rocket1}", _events.Log);
    }

    [Fact]
    public void Multi_launcher_loads_then_fires_its_salvo()
    {
        var hangar = WithLauncher(ItemType.MultiLauncher1, rockets: 10); // 4 rockets, one every 1.5 s
        var (map, player, _) = Setup(hangar);

        Run(map, 0, 4400);
        Assert.Empty(_events.Rockets);

        Run(map, 4450, 4500); // the fourth rocket is loaded at 4500
        Assert.Equal([(player.Id, 4)], _events.Rockets.Select(r => (r.attacker, r.count)).ToList());
        Assert.Equal(6, hangar.AmmoCount(AmmoType.Rocket1));

        Run(map, 4550, 5500);
        Assert.Equal(4, _events.RocketHits.Count);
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
    public void Without_automation_launchers_fire_only_when_the_pilot_launches()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 10);
        HangarRules.BuyItem(hangar, ItemType.MultiLauncher1);
        HangarRules.Equip(hangar, hangar.Items.Last().Id, 1);
        HangarRules.SetAutomation(hangar, 1, false);
        HangarRules.SetAutomation(hangar, 2, false);
        var (map, player, _) = Setup(hangar);

        Run(map, 0, 7000); // the multi launcher is full (4) by 4500, but waits
        Assert.Empty(_events.Rockets);

        map.LaunchRockets(player);
        map.Update(7050);
        Assert.Equal([1, 4], _events.Rockets.Select(r => r.count).Order().ToList());

        map.LaunchRockets(player);
        map.Update(7100); // the launcher is reloading and nothing is loaded yet
        Assert.Equal(2, _events.Rockets.Count);

        Run(map, 7150, 8700); // one rocket loaded at 8550
        map.LaunchRockets(player);
        map.Update(8750);
        Assert.Equal(1, _events.Rockets.Last().count);
    }

    [Fact]
    public void Launching_needs_no_laser_attack()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 2);
        var (map, player, npc) = Setup(hangar);
        map.SetAttacking(player, false, 0);
        Run(map, 0, 1000);
        Assert.Empty(_events.Rockets);
        map.LaunchRockets(player);
        map.Update(1050);
        Assert.Single(_events.Rockets, r => r.attacker == player.Id);
        Assert.Equal(npc.Id, player.TargetId);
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
