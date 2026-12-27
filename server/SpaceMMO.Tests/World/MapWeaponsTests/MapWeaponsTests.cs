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

/// <summary>Weapons turned on and off one by one or in groups (<see cref="Map.SetWeapons"/>).</summary>
public class MapWeaponsTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    /// <summary>A Lancer with these in its weapon slots, 25 m from a Spartakus it has locked; nobody dies.</summary>
    private (Map Map, ShipEntity Player, ShipEntity Npc, HangarState Hangar, int[] Ids) Setup(params ItemType[] weapons) => Setup(ShipType.Lancer, weapons);

    private (Map Map, ShipEntity Player, ShipEntity Npc, HangarState Hangar, int[] Ids) Setup(ShipType ship, params ItemType[] weapons)
    {
        var hangar = Hangars.Veteran(credits: 10_000_000).Without(SkillType.QuickLoading, SkillType.Guidance);
        HangarRules.BuyShip(hangar, ship);
        HangarRules.ActivateShip(hangar, ship);
        var ids = new List<int>();
        foreach (var weapon in weapons)
        {
            Assert.True(HangarRules.BuyItem(hangar, weapon).Ok);
            ids.Add(hangar.Items[^1].Id);
            Assert.True(HangarRules.Equip(hangar, ids[^1]).Ok);
        }
        HangarRules.BuyAmmo(hangar, AmmoType.Rocket1, 100);
        var spawner = new SpawnerConfig(ShipType.Spartakus, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 60_000);
        var map = new Map(_events, new Random(5), [spawner]) { RocketHitChance = 1f };
        map.Update(0);
        var npc = map.AliveShips.Single();
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(25, 0), 0);
        npc.Hull = player.Hull = 100_000_000;
        map.SelectTarget(player, npc.Id, 0);
        return (map, player, npc, hangar, ids.ToArray());
    }

    private static int LaserRounds(HangarState hangar) => AmmoCatalog.Lasers.Sum(hangar.AmmoCount);

    [Fact]
    public void One_laser_fires_alone_with_its_own_damage_and_round()
    {
        var (map, player, _, hangar, ids) = Setup(ItemType.Laser1, ItemType.Laser1, ItemType.Laser1, ItemType.RocketLauncher1);
        map.SetWeapons(player, [ids[1]], true, 0, 0);
        Assert.Equal([ids[1]], Map.WeaponsOn(player));

        var rounds = LaserRounds(hangar);
        map.Update(TickMs);
        Assert.Equal(1, rounds - LaserRounds(hangar));
        Assert.Empty(_events.Rockets); // launchers do not join in by themselves
        Assert.InRange(player.Volley!.DamageMax, 1, player.Stats.LaserDamageMax / 3 + 1);

        map.SetWeapons(player, [ids[0], ids[2]], true, 0, 100); // the others too: as much as all of them
        Assert.Equal(ids[..3], Map.WeaponsOn(player).Order());
        rounds = LaserRounds(hangar);
        Run(map, 100, 100 + player.Stats.FireIntervalMs);
        Assert.Equal(3, rounds - LaserRounds(hangar));
        Assert.Equal(player.Stats.LaserDamageMax, player.Volley!.DamageMax);
    }

    [Fact]
    public void A_weapon_the_ship_has_no_power_for_neither_fires_nor_turns_on()
    {
        // 150 power and CPU: three LZ-5 (45 each); the fourth and the launcher stay offline.
        var (map, player, _, hangar, ids) = Setup(ItemType.Laser6, ItemType.Laser6, ItemType.Laser6, ItemType.Laser6, ItemType.RocketLauncher1);
        map.SetWeapons(player, ids[3..], true, 0, 0);
        Assert.False(player.Fighting);
        map.SetAttacking(player, true, 0);
        Assert.Equal(ids[..3], Map.WeaponsOn(player).Order());
        var rounds = LaserRounds(hangar);
        map.Update(TickMs);
        Assert.Equal(3, rounds - LaserRounds(hangar));
        Run(map, 100, 5000);
        Assert.Empty(_events.Rockets);
    }

    [Fact]
    public void Turning_the_last_weapon_off_ends_the_attack()
    {
        var (map, player, _, _, ids) = Setup(ItemType.Laser1, ItemType.Laser1);
        map.SetWeapons(player, ids, true, 0, 0);
        map.SetWeapons(player, [ids[0]], false, 0, 0);
        Assert.True(player.Attacking);
        Assert.Equal([ids[1]], Map.WeaponsOn(player));
        map.SetWeapons(player, [ids[1]], false, 0, 0);
        Assert.False(player.Fighting);
        Assert.Empty(Map.WeaponsOn(player));
        map.SetAttacking(player, true, 0); // a full attack afterwards: every laser
        Assert.Equal(ids.Order(), Map.WeaponsOn(player).Order());
    }

    [Fact]
    public void Launchers_turned_on_one_by_one_each_fire_when_loaded_themselves()
    {
        var (map, player, _, _, ids) = Setup(ItemType.RocketLauncher1, ItemType.RocketLauncher1, ItemType.Laser1);
        map.SetWeapons(player, [ids[0]], true, 0, 0);
        Assert.False(player.Attacking);
        Run(map, 0, 950);
        Assert.Equal([1], _events.Rockets.Select(r => r.count));

        map.SetWeapons(player, [ids[1]], true, 0, 1000); // still loaded: fires at once
        Run(map, 1000, 2950);
        Assert.Equal([1, 1], _events.Rockets.Select(r => r.count));
        Assert.Equal(3000, _events.Launchers[^1].ReadyMs(ids[0]));
        Assert.Equal(4000, _events.Launchers[^1].ReadyMs(ids[1]));

        Run(map, 3000, 3950);
        Assert.Equal(3, _events.Rockets.Count);
        Run(map, 4000, 4050);
        Assert.Equal(4, _events.Rockets.Count);
    }

    [Fact]
    public void Turning_one_off_in_a_full_attack_leaves_the_rest_on()
    {
        var (map, player, _, _, ids) = Setup(ItemType.Laser1, ItemType.Laser1, ItemType.RocketLauncher1);
        map.SetAttacking(player, true, 0);
        Assert.Equal(ids[..2], Map.WeaponsOn(player).Order()); // the launcher does not join in
        map.SetRocketAttack(player, true, 0);
        Assert.Equal(ids.Order(), Map.WeaponsOn(player).Order());

        map.SetWeapons(player, [ids[0]], false, 0, 0);
        Assert.Equal(new[] { ids[1], ids[2] }.Order(), Map.WeaponsOn(player).Order());
        map.SetWeapons(player, [ids[1]], false, 0, 0);
        Assert.False(player.Attacking);
        Assert.True(player.RocketAttack); // the rockets go on alone
        map.SetAttacking(player, false, 0); // ceasing fire stops everything
        Assert.False(player.Fighting);
    }

    [Fact]
    public void Weapons_not_on_the_ship_or_without_a_target_are_ignored()
    {
        var (map, player, _, hangar, ids) = Setup(ItemType.Laser1);
        HangarRules.BuyItem(hangar, ItemType.Laser1);
        map.SetWeapons(player, [hangar.Items[^1].Id, 999_999, WeaponsPacket.Drones], true, 0, 0); // in the hangar, unknown, no drones
        Assert.False(player.Fighting);
        map.SelectTarget(player, 0, 0);
        map.SetWeapons(player, ids, true, 0, 0);
        Assert.False(player.Fighting);
    }

    [Fact]
    public void A_weapon_taken_off_stops_and_the_others_go_on()
    {
        var (map, player, _, hangar, ids) = Setup(ItemType.Laser1, ItemType.Laser1);
        map.SetWeapons(player, [ids[0]], true, 0, 0);
        HangarRules.Unequip(hangar, ids[0]);
        map.ApplyLoadout(player, 0);
        Assert.False(player.Attacking);
        Assert.Empty(Map.WeaponsOn(player));
    }

    [Fact]
    public void The_drones_lasers_are_one_weapon()
    {
        var (map, player, _, hangar, ids) = Setup(ShipType.Bastion, ItemType.Laser1);
        Assert.True(HangarRules.BuyDrone(hangar, DroneType.Spark).Ok);
        var drone = hangar.Drones[^1].Id;
        Assert.True(HangarRules.SetShipDrone(hangar, drone, true, hangar.ActiveShip).Ok);
        HangarRules.BuyItem(hangar, ItemType.Laser1);
        Assert.True(HangarRules.EquipDrone(hangar, hangar.Items[^1].Id, drone).Ok);
        map.ApplyLoadout(player, 0);

        map.SetWeapons(player, [WeaponsPacket.Drones], true, 0, 0);
        Assert.Equal([WeaponsPacket.Drones], Map.WeaponsOn(player));
        map.Update(TickMs);
        Assert.Equal([hangar.Items[^1].Id], player.Volley!.Lasers.Select(laser => laser.Id));
        map.SetWeapons(player, ids, true, 0, 100);
        Assert.Equal(2, Map.WeaponsOn(player).Count);
    }

    [Fact]
    public void Only_the_tools_turned_on_mine()
    {
        var map = new Map(_events, new Random(7), [], MapCatalog.Get(MapCatalog.MiningMap),
            oreFields: [new OreFieldConfig(new Vector2(1000, 600), 50, 1, 600_000, [(MaterialType.Iron, 1)], Rocks: true)]);
        map.Update(0);
        var rock = Assert.Single(map.Ores);
        var hangar = HangarState.CreateStarter(0);
        hangar.Items.Clear();
        hangar.Skills.Lines = [SkillLine.Mining];
        var cycle = MiningMath.CycleMs(hangar);
        for (var id = 1; id <= 3; id++)
        {
            hangar.Items.Add(new OwnedItem { Id = id, Type = ItemType.MiningLaser1, At = Hangars.Home });
            Assert.True(HangarRules.Equip(hangar, id, hangar.ActiveShip).Ok);
        }
        var player = map.SpawnPlayerShip("Alpha", 0, position: rock.Position + new Vector2(10, 0), hangar: hangar);

        map.SetWeapons(player, [2], true, rock.Id, 0);
        Assert.Equal([2], Map.WeaponsOn(player));
        Run(map, 0, cycle + 100);
        var one = hangar.Materials[MaterialType.Iron];
        var yield = MiningMath.Yield(hangar, MaterialType.Iron) / 3;
        Assert.InRange(one, (int)yield, (int)yield + 1);

        map.CollectOre(player, rock.Id, cycle + 100); // all of them, from the next cycle on
        Assert.Equal(3, Map.WeaponsOn(player).Count);
        map.SetWeapons(player, [1, 2, 3], false, rock.Id, cycle + 100);
        Assert.Equal(0, player.MineOreId);
    }
}
