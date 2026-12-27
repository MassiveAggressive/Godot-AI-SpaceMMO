using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapLootTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    /// <summary>A strong player next to one NPC on <paramref name="mapId"/>, attacking it until it dies.</summary>
    private (Map map, ShipEntity player, long diedAt) Kill(ShipType npcType, int mapId)
    {
        var spawner = new SpawnerConfig(npcType, new Vector2(1500, 300), Radius: 1, Count: 1, RespawnDelayMs: 600_000);
        var map = new Map(_events, new Random(4), [spawner], MapCatalog.Get(mapId));
        map.Update(0);
        var npc = map.AliveShips.Single();
        var hangar = Hangars.Veteran(credits: 100_000_000);
        for (var i = 0; i < 4; i++) HangarRules.BuyItem(hangar, ItemType.Laser3);
        HangarRules.UnequipAll(hangar); // for the Bastion
        HangarRules.BuyShip(hangar, ShipType.Bastion);
        HangarRules.ActivateShip(hangar, ShipType.Bastion);
        foreach (var item in hangar.Items.Where(item => ItemCatalog.Get(item.Type).IsLaser).ToList())
            HangarRules.Equip(hangar, item.Id);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Move = MoveState.Stationary(npc.PositionAt(0) + new Vector2(30, 0), 0);
        map.SelectTarget(player, npc.Id, 0);
        map.SetAttacking(player, true, 0);
        long t = 0;
        while (!npc.IsDead && t < 600_000) map.Update(t += TickMs);
        Assert.True(npc.IsDead);
        return (map, player, t);
    }

    [Fact]
    public void Killed_npcs_leave_loot_the_killer_collects_by_flying_onto_it_when_sent()
    {
        var (map, player, diedAt) = Kill(ShipType.Ikarus, MapCatalog.Default.Id);
        var loot = Assert.Single(_events.Loot);
        Assert.Equal(player.Id, loot.OwnerId);
        Assert.Equal(MaterialCatalog.DropAmount(ShipType.Ikarus), loot.Materials.Values.Sum());
        Assert.Single(map.LootBoxes);

        // Flying over it is not enough.
        player.Move = MoveState.Stationary(loot.Position, diedAt);
        map.Update(diedAt + TickMs);
        Assert.Empty(_events.LootGone);

        // Sent to it, the ship collects it once on it.
        player.Move = MoveState.Stationary(loot.Position + new Vector2(40, 0), diedAt + TickMs);
        map.CollectLoot(player, loot.Id, diedAt + TickMs);
        var t = diedAt + TickMs;
        while (_events.LootGone.Count == 0 && t < diedAt + 20_000) map.Update(t += TickMs);
        Assert.Equal((loot.Id, true), Assert.Single(_events.LootGone));
        Assert.Empty(map.LootBoxes);
    }

    [Fact]
    public void A_full_hold_takes_what_fits_and_leaves_the_rest_in_the_box()
    {
        var (map, player, diedAt) = Kill(ShipType.Ikarus, MapCatalog.Default.Id);
        var loot = _events.Loot[0];
        var hangar = player.Hangar!;
        var dropped = loot.Materials.Values.Sum();
        Assert.True(dropped >= 2);
        hangar.Materials.Clear();
        hangar.Materials[MaterialType.Quartz] = hangar.CargoRoom - 1; // room for one unit

        player.Move = MoveState.Stationary(loot.Position, diedAt);
        map.CollectLoot(player, loot.Id, diedAt);
        for (var t = diedAt + TickMs; t <= diedAt + 2 * MaterialCatalog.LootGatherMs; t += TickMs) map.Update(t);
        Assert.Equal(0, hangar.CargoRoom);
        Assert.Equal(dropped - 1, loot.Materials.Values.Sum());
        Assert.Empty(_events.LootGone);
        Assert.Single(map.LootBoxes);
        Assert.Equal(1, _events.CargoFullCount);

        hangar.Materials[MaterialType.Quartz] = 0; // sold: room again
        var again = diedAt + 3 * MaterialCatalog.LootGatherMs;
        map.CollectLoot(player, loot.Id, again);
        for (var t = again + TickMs; t <= again + 2 * MaterialCatalog.LootGatherMs; t += TickMs) map.Update(t);
        Assert.Equal((loot.Id, true), Assert.Single(_events.LootGone));
        Assert.Equal(dropped, hangar.Materials.Values.Sum());
    }

    [Fact]
    public void A_blueprint_copy_in_the_box_goes_into_the_hold_once_there_is_room()
    {
        var (map, player, diedAt) = Kill(ShipType.Ikarus, MapCatalog.Default.Id);
        var loot = _events.Loot[0];
        Assert.Null(loot.Blueprint); // an ordinary creature
        loot.Blueprint = (ItemType.Laser3, 4);
        var hangar = player.Hangar!;
        hangar.Materials[MaterialType.Quartz] = hangar.CargoCapacity;
        player.Move = MoveState.Stationary(loot.Position, diedAt);
        map.CollectLoot(player, loot.Id, diedAt);
        for (var t = diedAt + TickMs; t <= diedAt + 2 * MaterialCatalog.LootGatherMs; t += TickMs) map.Update(t);
        Assert.Empty(hangar.Blueprints); // full
        Assert.NotNull(loot.Blueprint);

        hangar.Materials[MaterialType.Quartz] -= hangar.CargoUsed - hangar.CargoCapacity + 1; // room for one unit
        var again = diedAt + 3 * MaterialCatalog.LootGatherMs;
        map.CollectLoot(player, loot.Id, again);
        for (var t = again + TickMs; t <= again + 2 * MaterialCatalog.LootGatherMs; t += TickMs) map.Update(t);
        var copy = Assert.Single(hangar.Blueprints);
        Assert.Equal(Place.InShip(hangar.ActiveShip), copy.At);
        Assert.Equal((ItemType.Laser3, 4), ((ItemType)copy.Product.Type, copy.RunsLeft));
        Assert.Equal("found:item:Laser3:4", Assert.Single(_events.Blueprints));
        Assert.Single(map.LootBoxes); // the materials did not fit
        Assert.Null(loot.Blueprint);
    }

    [Fact]
    public void Another_move_gives_up_the_box()
    {
        var (map, player, diedAt) = Kill(ShipType.Ikarus, MapCatalog.Default.Id);
        var loot = _events.Loot[0];
        player.Move = MoveState.Stationary(loot.Position + new Vector2(40, 0), diedAt);
        map.CollectLoot(player, loot.Id, diedAt);
        map.MoveTo(player, loot.Position + new Vector2(-10, 0), diedAt + TickMs); // passes over it
        for (var t = diedAt + TickMs; t < diedAt + 20_000; t += TickMs) map.Update(t);
        Assert.Empty(_events.LootGone.Where(gone => gone.Item2));
    }

    [Fact]
    public void Loot_left_too_long_goes()
    {
        var (map, _, diedAt) = Kill(ShipType.Ikarus, MapCatalog.Default.Id);
        map.Update(diedAt + Map.LootLifetimeMs + TickMs);
        Assert.Equal((_events.Loot[0].Id, false), Assert.Single(_events.LootGone));
    }

    [Fact]
    public void Eter_is_paid_only_from_tier_five_on()
    {
        Kill(ShipType.Spartakus, MapCatalog.IdOf(1, 4));
        Assert.Equal(0, _events.EterRewards.Single());
        _events.EterRewards.Clear();
        Kill(ShipType.Spartakus, MapCatalog.IdOf(1, 5));
        Assert.Equal(ShipCatalog.Get(ShipType.Spartakus).EterReward, _events.EterRewards.Single());
    }
}
