using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapEconomyTests
{
    private const int TickMs = 50;

    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    private static void Place(ShipEntity ship, Vector2 position, long nowMs) =>
        ship.Move = MoveState.Stationary(position, nowMs);

    private (Map map, ShipEntity npc) MapWithNpc(ShipType type, Vector2 at, bool safeZone = false)
    {
        var spawner = new SpawnerConfig(type, at, Radius: 1, Count: 1, RespawnDelayMs: 60_000);
        var map = new Map(_events, new Random(5), [spawner]) { StationSafeZone = safeZone };
        map.Update(0);
        return (map, map.AliveShips.Single());
    }

    private static void Attack(Map map, ShipEntity attacker, ShipEntity target, long nowMs)
    {
        map.SelectTarget(attacker, target.Id, nowMs);
        map.SetAttacking(attacker, true, nowMs);
    }

    [Fact]
    public void Paid_ammunition_multiplies_damage_and_is_used_up()
    {
        var (map, npc) = MapWithNpc(ShipType.Spartakus, new Vector2(1500, 300));
        var hangar = HangarState.CreateStarter(credits: 1000);
        HangarRules.BuyAmmo(hangar, AmmoType.Plasma, 4); // two shots with two lasers
        HangarRules.SelectAmmo(hangar, AmmoType.Plasma);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        Place(player, npc.PositionAt(0) + new Vector2(30, 0), 0);
        Attack(map, player, npc, 0);

        Run(map, 0, 2999); // shots at 0, 1000 (plasma) and 2000 (standard, the starter rounds)

        var shots = _events.Shots.Where(s => s.attacker == player.Id).ToList();
        Assert.Equal(3, shots.Count);
        Assert.All(shots.Take(2).Where(s => s.hit), s => Assert.InRange(s.damage, 270, 390));
        Assert.All(shots.Skip(2).Where(s => s.hit), s => Assert.InRange(s.damage, 90, 130));
        Assert.Equal(AmmoType.Standard, hangar.SelectedAmmo);
        Assert.Equal(0, hangar.AmmoCount(AmmoType.Plasma));
        Assert.Contains($"ammo {player.Id} {AmmoType.Plasma}", _events.Log);
    }

    [Fact]
    public void A_player_out_of_laser_ammunition_stops_firing()
    {
        var (map, npc) = MapWithNpc(ShipType.Spartakus, new Vector2(1500, 300));
        var hangar = HangarState.CreateStarter();
        hangar.Ammo.Clear();
        hangar.Ammo[AmmoType.Standard] = 2; // one shot with two lasers
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        Place(player, npc.PositionAt(0) + new Vector2(30, 0), 0);
        Attack(map, player, npc, 0);

        Run(map, 0, 3000);

        Assert.Single(_events.Shots, s => s.attacker == player.Id);
        Assert.False(player.Attacking);
        Assert.Equal(npc.Id, player.TargetId);
    }

    [Fact]
    public void Nobody_fires_into_or_out_of_the_station()
    {
        var station = WorldConfig.StationPosition;
        var (map, npc) = MapWithNpc(ShipType.Ikarus, station + new Vector2(200, 0), safeZone: true);
        var player = map.SpawnPlayerShip("Alpha", 0);
        Place(npc, station + new Vector2(WorldConfig.StationRadius + 20, 0), 0);
        Place(player, station + new Vector2(WorldConfig.StationRadius - 10, 0), 0); // inside, 30 m from the NPC
        Attack(map, player, npc, 0);
        Attack(map, npc, player, 0);

        Run(map, 0, 3000);
        Assert.Empty(_events.Shots);
        Assert.True(player.Attacking); // fires once out of the zone

        Place(player, station + new Vector2(WorldConfig.StationRadius + 50, 0), 3050);
        Run(map, 3050, 4000);
        Assert.Contains(_events.Shots, s => s.attacker == player.Id);
    }

    [Fact]
    public void Aggressive_npcs_leave_players_at_the_station_alone()
    {
        var station = WorldConfig.StationPosition;
        var (map, npc) = MapWithNpc(ShipType.Spartakus, station + new Vector2(WorldConfig.StationRadius + 30, 0),
            safeZone: true);
        var player = map.SpawnPlayerShip("Alpha", 0);
        Place(player, station, 0);

        Run(map, 0, 5000);
        Assert.Equal(0, npc.TargetId);
    }

    [Fact]
    public void Changing_ship_or_equipment_changes_the_values_on_the_map()
    {
        var map = new Map(_events, new Random(1));
        var hangar = HangarState.CreateStarter(credits: 100_000);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Hull = 1000;

        HangarRules.BuyItem(hangar, ItemType.Shield2);
        HangarRules.Equip(hangar, hangar.Items[^1].Id, 1);
        map.ApplyLoadout(player, 100);
        Assert.Equal(5000, player.Stats.MaxShield);
        Assert.Equal(1000, player.Hull); // same ship: damage stays
        Assert.Contains($"changed {player.Id}", _events.Log);

        HangarRules.BuyShip(hangar, ShipType.Lancer);
        HangarRules.ActivateShip(hangar, ShipType.Lancer);
        map.ApplyLoadout(player, 200);
        Assert.Equal(ShipType.Lancer, player.Type);
        Assert.Equal(8000, player.Hull); // another ship: comes repaired
        Assert.Equal(0, player.Stats.LaserDamageMax);
    }

    [Fact]
    public void Each_configuration_keeps_its_own_shield()
    {
        var map = new Map(_events, new Random(5));
        var hangar = HangarState.CreateStarter(credits: 1_000_000);
        HangarRules.BuyItem(hangar, ItemType.Shield3);
        Assert.True(HangarRules.Equip(hangar, hangar.Items.Last().Id, 2).Ok); // config 2 has a bigger shield
        var ship = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        var smallMax = ship.Stats.MaxShield;
        ship.Shield = smallMax / 3;

        Assert.True(HangarRules.SwitchConfig(hangar, 2).Ok);
        map.ApplyLoadout(ship, 0);
        Assert.True(ship.Stats.MaxShield > smallMax);
        Assert.Equal(ship.Stats.MaxShield, ship.Shield); // config 2 was full, not config 1's third

        ship.Shield = 100;
        Assert.True(HangarRules.SwitchConfig(hangar, 1).Ok);
        map.ApplyLoadout(ship, 0);
        Assert.Equal(smallMax / 3, ship.Shield);
        Assert.True(HangarRules.SwitchConfig(hangar, 2).Ok);
        map.ApplyLoadout(ship, 0);
        Assert.Equal(100, ship.Shield);
    }
}
