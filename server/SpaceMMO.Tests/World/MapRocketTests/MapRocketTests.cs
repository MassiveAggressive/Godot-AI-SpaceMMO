using System.Numerics;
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

    /// <summary>A map with a Spartakus (lots of hull) and a player 50 m from it, in rocket range, firing at it.</summary>
    /// <param name="sure">The pilot's rockets never miss (full rocket accuracy), so hits can be counted.</param>
    private (Map map, ShipEntity player, ShipEntity npc) Setup(HangarState hangar, bool sure = true)
    {
        if (sure) hangar.Skills.Levels[SkillType.RocketAccuracy] = SkillCatalog.MaxLevel;
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 60_000);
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
        var salvo = ItemCatalog.Get(launcher).Category == ItemCategory.MultiLauncher;
        if (rockets > 0) HangarRules.BuyAmmo(hangar, salvo ? AmmoType.Salvo1 : AmmoType.Rocket1, rockets);
        return hangar;
    }

    private static void AddMultiLauncher(HangarState hangar, int salvoRockets)
    {
        HangarRules.BuyItem(hangar, ItemType.MultiLauncher1);
        HangarRules.Equip(hangar, hangar.Items.Last().Id, 1);
        if (salvoRockets > 0) HangarRules.BuyAmmo(hangar, AmmoType.Salvo1, salvoRockets);
    }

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
        Assert.Equal(6, hangar.AmmoCount(AmmoType.Salvo1));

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
    public void Without_automation_only_the_rocket_launcher_fires_when_the_pilot_launches()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 10);
        AddMultiLauncher(hangar, salvoRockets: 10);
        HangarRules.SetAutomation(hangar, 1, false);
        HangarRules.SetAutomation(hangar, 2, false);
        var (map, player, _) = Setup(hangar);

        Run(map, 0, 7000); // the multi launcher is full (4) by 4500, but waits
        Assert.Empty(_events.Rockets);

        map.LaunchRockets(player);
        map.Update(7050);
        Assert.Equal([1], _events.Rockets.Select(r => r.count).ToList()); // the rocket launcher only

        map.LaunchRockets(player);
        map.Update(7100); // the launcher is reloading
        Assert.Single(_events.Rockets);

        Run(map, 7150, 20000); // the full multi launcher never fires without its automation
        Assert.Single(_events.Rockets);
    }

    [Fact]
    public void Each_launcher_fires_its_own_rockets()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 0);
        AddMultiLauncher(hangar, salvoRockets: 0);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket2, 5);
        var (map, player, _) = Setup(hangar);

        Run(map, 0, 8000); // no salvo rockets: the multi launcher never loads, the rocket launcher fires R-2

        Assert.All(_events.Rockets, r => Assert.Equal(1, r.count));
        Assert.Equal(AmmoType.Rocket2, hangar.SelectedRocket);
        Assert.Equal(0, player.RocketsLoaded);
        Assert.All(_events.RocketHits, h => Assert.Equal(AmmoCatalog.Get(AmmoType.Rocket2).Damage, h.damage));
    }

    [Fact]
    public void Loaded_salvo_rockets_stay_loaded_on_the_next_map_and_in_the_saved_hangar()
    {
        var hangar = HangarState.CreateStarter(credits: 1_000_000);
        AddMultiLauncher(hangar, salvoRockets: 10);
        HangarRules.SetAutomation(hangar, 2, false);
        var (map, player, _) = Setup(hangar);
        Run(map, 0, 1600);
        Assert.Equal(2, player.RocketsLoaded);
        map.RemovePlayerShip(player);

        // Another server reads the hangar back from what was saved.
        var saved = HangarJson.Read(HangarJson.Write(hangar), hangar.Credits);
        var next = new Map(new RecordingMapEvents(), new Random(6));
        var arrived = next.SpawnPlayerShip("Alpha", 2000, hangar: saved);
        Assert.Equal(2, arrived.RocketsLoaded);
        next.Update(2000);
        Assert.True(arrived.RocketsLoaded >= 2);
    }

    [Fact]
    public void Choosing_other_rockets_loads_the_launchers_again_from_the_start()
    {
        var hangar = WithLauncher(ItemType.RocketLauncher1, rockets: 10);
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket2, 10);
        AddMultiLauncher(hangar, salvoRockets: 10);
        HangarRules.BuyAmmo(hangar, AmmoType.Salvo2, 10);
        HangarRules.SetAutomation(hangar, 1, false);
        HangarRules.SetAutomation(hangar, 2, false);
        var (map, player, _) = Setup(hangar);
        Run(map, 0, 1600);
        Assert.Equal(2, player.RocketsLoaded);
        var rocketReady = player.NextRocketMs;

        hangar.SelectedSalvo = AmmoType.Salvo2;
        hangar.SelectedRocket = AmmoType.Rocket2;
        map.Update(1650);

        Assert.Equal(0, player.RocketsLoaded);
        Assert.Equal(1650 + ItemCatalog.Get(ItemType.MultiLauncher1).ReloadMs, player.NextLoadMs);
        Assert.Equal(1650 + ItemCatalog.Get(ItemType.RocketLauncher1).ReloadMs, player.NextRocketMs);
        Assert.True(player.NextRocketMs > rocketReady);
        Run(map, 1700, 1650 + ItemCatalog.Get(ItemType.MultiLauncher1).ReloadMs);
        Assert.Equal(1, player.RocketsLoaded);
    }

    [Fact]
    public void The_pilot_fires_what_the_multi_launcher_has_loaded()
    {
        var hangar = HangarState.CreateStarter(credits: 1_000_000);
        AddMultiLauncher(hangar, salvoRockets: 10);
        HangarRules.SetAutomation(hangar, 2, false);
        var (map, player, _) = Setup(hangar);

        Run(map, 0, 1600); // loaded at 0 and 1500
        Assert.Equal(2, player.RocketsLoaded);
        Assert.Equal((byte)2, _events.Launchers[^1].SalvoLoaded);
        Assert.Equal((byte)4, _events.Launchers[^1].SalvoSize);

        map.LaunchRockets(player, LaunchRocketsPacket.MultiLauncher);
        map.Update(1650);

        Assert.Equal([2], _events.Rockets.Select(r => r.count).ToList());
        Assert.Equal(0, player.RocketsLoaded);
        Assert.Equal((byte)0, _events.Launchers[^1].SalvoLoaded);
        Assert.Equal(8, hangar.AmmoCount(AmmoType.Salvo1));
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
