using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapExtraTests
{
    private const int TickMs = 50;
    private readonly RecordingMapEvents _events = new();

    private static void Run(Map map, long fromMs, long toMs)
    {
        for (var t = fromMs; t <= toMs; t += TickMs) map.Update(t);
    }

    private (Map map, ShipEntity player) Setup(bool teleporter = true)
    {
        var map = new Map(_events, new Random(1));
        var hangar = HangarState.CreateStarter(credits: 1_000_000);
        if (teleporter)
        {
            Assert.True(HangarRules.BuyItem(hangar, ItemType.Teleporter).Ok);
            Assert.True(HangarRules.Equip(hangar, hangar.Items.Last().Id, 1).Ok);
        }
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        player.Move = MoveState.Stationary(new Vector2(1500, 300), 0);
        return (map, player);
    }

    [Fact]
    public void The_teleporter_sends_the_ship_to_the_map_picked_after_its_delay_and_then_reloads()
    {
        var (map, player) = Setup();
        var to = MapCatalog.IdOf(2, 5);
        const long start = 1000;
        Assert.Equal(HangarError.None, map.UseExtra(player, ItemType.Teleporter, to, start));
        Assert.Equal(HangarError.NotReady, map.UseExtra(player, ItemType.Teleporter, to, start)); // under way

        if (HangarRules.TeleportDelayMs > TickMs)
        {
            Run(map, start, start + HangarRules.TeleportDelayMs - TickMs);
            Assert.Empty(_events.Teleports);
        }
        map.Update(start + HangarRules.TeleportDelayMs);
        Assert.Equal([player.Id], _events.Teleports);
        Assert.Equal([to], _events.TeleportMaps);

        var reload = ItemCatalog.Get(ItemType.Teleporter).ReloadMs;
        if (reload > 0) Assert.Equal(HangarError.NotReady, map.UseExtra(player, ItemType.Teleporter, to, start + reload - 1));
        Assert.Equal(HangarError.None, map.UseExtra(player, ItemType.Teleporter, to, start + reload));
    }

    [Fact]
    public void The_teleporter_needs_another_map_that_exists()
    {
        var (map, player) = Setup();
        Assert.Equal(HangarError.NoSuchMap, map.UseExtra(player, ItemType.Teleporter, 99, 0));
        Assert.Equal(HangarError.SameMap, map.UseExtra(player, ItemType.Teleporter, map.Definition.Id, 0));
        Assert.Equal(HangarError.NoTeleport, map.UseExtra(player, ItemType.Teleporter, MapCatalog.PirateOutpost, 0));
        Assert.Equal(HangarError.NoTeleport, map.UseExtra(player, ItemType.Teleporter, MapCatalog.PirateGate, 0));
    }

    [Fact]
    public void Nobody_teleports_out_of_a_pirate_map()
    {
        var map = new Map(_events, new Random(1), definition: MapCatalog.Get(MapCatalog.PirateFields));
        var hangar = HangarState.CreateStarter(credits: 1_000_000);
        Assert.True(HangarRules.BuyItem(hangar, ItemType.Teleporter).Ok);
        Assert.True(HangarRules.Equip(hangar, hangar.Items.Last().Id, 1).Ok);
        var player = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        Assert.Equal(HangarError.NoTeleport, map.UseExtra(player, ItemType.Teleporter, MapCatalog.DeepMap, 0));
        Assert.Equal(HangarError.NoTeleport, map.UseExtra(player, ItemType.Teleporter, MapCatalog.HomeOf(Shared.Gameplay.Faction.Helion), 0));
    }

    [Fact]
    public void Only_a_fitted_teleporter_works_it_has_no_levels_and_dying_cancels_it()
    {
        var (bare, pilot) = Setup(teleporter: false);
        Assert.Equal(HangarError.NoExtra, bare.UseExtra(pilot, ItemType.Teleporter, MapCatalog.IdOf(1, 2), 0));

        var (map, player) = Setup();
        Assert.Equal(HangarError.NotAllowed, HangarRules.Upgrade(player.Hangar!, player.Hangar!.Items.Last().Id).Error);
        Assert.Equal(HangarError.None, map.UseExtra(player, ItemType.Teleporter, MapCatalog.IdOf(1, 2), 0));
        map.Damage(player, player.Hull + player.Shield + 1, null, 1000);
        Run(map, 1000, HangarRules.TeleportDelayMs + 1000);
        Assert.Empty(_events.Teleports);
    }
}
