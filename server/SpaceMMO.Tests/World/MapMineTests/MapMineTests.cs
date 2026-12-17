using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapMineTests
{
    private const int TickMs = 50;
    private static readonly Vector2 Spot = new(1500, 300);

    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    private static void Place(ShipEntity ship, Vector2 position, long nowMs) => ship.Move = MoveState.Stationary(position, nowMs);

    /// <summary>A passive Ikarus far away and a player with a mine layer and some of each mine, on <see cref="Spot"/>.</summary>
    private (Map map, ShipEntity player, ShipEntity npc) Setup(bool layer = true)
    {
        var spawner = new SpawnerConfig(ShipType.Ikarus, new Vector2(2500, 900), Radius: 1, Count: 1, RespawnDelayMs: 60_000);
        var map = new Map(_events, new Random(5), [spawner]);
        map.Update(0);
        var npc = map.AliveShips.Single();
        var hangar = HangarState.CreateStarter(credits: 1_000_000);
        if (layer)
        {
            HangarRules.BuyItem(hangar, ItemType.MineLayer1);
            Assert.True(HangarRules.Equip(hangar, hangar.Items.Last().Id, 1).Ok);
        }
        HangarRules.BuyAmmo(hangar, AmmoType.BlastMine, 3);
        HangarRules.BuyAmmo(hangar, AmmoType.SlowMine, 3);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        Place(player, Spot, 0);
        return (map, player, npc);
    }

    [Fact]
    public void A_mine_is_armed_after_five_seconds_and_goes_off_under_a_ship()
    {
        var (map, player, npc) = Setup();
        Assert.Equal(HangarError.None, map.LayMine(player, AmmoType.BlastMine, 0));
        Assert.Equal(2, player.Hangar!.AmmoCount(AmmoType.BlastMine));
        Place(player, Spot + new Vector2(200, 0), 0);
        Place(npc, Spot, 0);

        for (var t = 0L; t < Map.MineArmMs; t += TickMs)
        {
            Place(npc, Spot, t); // keep it on the mine while it is not armed
            map.Update(t);
        }
        Assert.Empty(_events.MinesGone);

        Place(npc, Spot, Map.MineArmMs);
        map.Update(Map.MineArmMs);

        Assert.Equal((_events.MinesLaid[0].Id, true), Assert.Single(_events.MinesGone));
        Assert.Contains(_events.RocketHits, h => h.attacker == player.Id && h.target == npc.Id
                                                 && h.damage == AmmoCatalog.Get(AmmoType.BlastMine).Damage);
        Assert.Empty(map.Mines);
    }

    [Fact]
    public void Its_own_layer_sets_it_off_too_once_it_is_armed()
    {
        var (map, player, _) = Setup();
        map.LayMine(player, AmmoType.BlastMine, 0);
        Run(map, 0, Map.MineArmMs - TickMs); // the player stays on it
        Assert.Empty(_events.MinesGone);

        map.Update(Map.MineArmMs);

        Assert.Equal((_events.MinesLaid[0].Id, true), Assert.Single(_events.MinesGone));
        Assert.True(player.Hull + player.Shield < player.Stats.MaxHull + player.Stats.MaxShield);
        Assert.Equal(0, player.LastAttackerId); // caught in its own blast, not attacked
    }

    [Fact]
    public void A_pet_sets_it_off_too()
    {
        var (map, player, _) = Setup();
        player.Hangar!.Pet = new OwnedPet();
        map.LayMine(player, AmmoType.BlastMine, 0);
        Place(player, Spot + new Vector2(300, 0), 0);
        Assert.Equal(HangarError.None, map.LaunchPet(player, true, 0));
        var pet = map.PetOf(player);
        Assert.NotNull(pet);
        Run(map, 0, Map.MineArmMs - TickMs);
        Assert.Empty(_events.MinesGone);

        Place(pet!, Spot, Map.MineArmMs);
        map.Update(Map.MineArmMs);

        Assert.Single(_events.MinesGone);
        Assert.Contains(_events.RocketHits, h => h.target == pet!.Id);
    }

    [Fact]
    public void A_slowing_mine_slows_the_ships_around_it_for_a_while()
    {
        var (map, player, npc) = Setup();
        map.LayMine(player, AmmoType.SlowMine, 0);
        Place(player, Spot + new Vector2(300, 0), 0);
        Run(map, 0, Map.MineArmMs - TickMs);

        var start = Map.MineArmMs;
        npc.Move = new MoveState(Spot, Spot + new Vector2(0, 2000), npc.Stats.Speed, start);
        map.Update(start);

        Assert.Single(_events.MinesGone);
        Assert.Equal(npc.Stats.Speed * 0.5f, npc.MoveSpeed, 3);
        Assert.Equal(npc.Stats.Speed * 0.5f, npc.Move.Speed, 3); // its course goes on, slower
        Assert.Equal(player.Stats.MaxHull, player.Hull);

        Assert.Contains((npc.Id, 0.5f), _events.SpeedChanges); // the pilot of a slowed ship is told

        Run(map, start + TickMs, start + AmmoCatalog.Get(AmmoType.SlowMine).EffectMs + TickMs);
        Assert.Equal(npc.Stats.Speed, npc.MoveSpeed, 3);
        Assert.Equal((npc.Id, 1f), _events.SpeedChanges[^1]);
    }

    [Fact]
    public void Laying_needs_a_mine_layer_that_has_reloaded_and_mines()
    {
        var (bare, pilot, _) = Setup(layer: false);
        Assert.Equal(HangarError.NoMineLayer, bare.LayMine(pilot, AmmoType.BlastMine, 0));

        var (map, player, _) = Setup();
        Assert.Equal(HangarError.UnknownAmmo, map.LayMine(player, AmmoType.Rocket1, 0));
        Assert.Equal(HangarError.None, map.LayMine(player, AmmoType.BlastMine, 0));
        Assert.Equal(HangarError.NotReady, map.LayMine(player, AmmoType.BlastMine, 1000));
        var reload = ItemCatalog.Get(ItemType.MineLayer1).ReloadMs;
        Assert.Equal(HangarError.None, map.LayMine(player, AmmoType.BlastMine, reload));
        Assert.Equal(HangarError.None, map.LayMine(player, AmmoType.BlastMine, 2 * reload));
        Assert.Equal(HangarError.NoRounds, map.LayMine(player, AmmoType.BlastMine, 3 * reload));
    }

    [Fact]
    public void Mines_stay_when_their_layer_leaves_the_map_and_still_go_off()
    {
        var (map, player, npc) = Setup();
        map.LayMine(player, AmmoType.BlastMine, 0);
        map.RemovePlayerShip(player);
        map.Update(50);
        Assert.Empty(_events.MinesGone);

        var hull = npc.Hull + npc.Shield;
        for (var t = 100L; t <= Map.MineArmMs + 100; t += TickMs)
        {
            Place(npc, Spot, t);
            map.Update(t);
        }
        Assert.Equal((_events.MinesLaid[0].Id, true), Assert.Single(_events.MinesGone));
        Assert.True(npc.IsDead || npc.Hull + npc.Shield < hull);
    }
}
