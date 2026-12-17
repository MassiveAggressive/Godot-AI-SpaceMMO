using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Movement;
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
    public void The_teleporter_sends_the_ship_home_after_its_delay_and_then_reloads()
    {
        var (map, player) = Setup();
        Assert.Equal(HangarError.None, map.UseExtra(player, ItemType.Teleporter, 0));
        Assert.Equal(HangarError.NotReady, map.UseExtra(player, ItemType.Teleporter, 100));

        Run(map, 0, HangarRules.TeleportDelayMs - TickMs);
        Assert.Empty(_events.Teleports);
        map.Update(HangarRules.TeleportDelayMs);
        Assert.Equal([player.Id], _events.Teleports);

        var reload = ItemCatalog.Get(ItemType.Teleporter).ReloadMs;
        Assert.Equal(HangarError.NotReady, map.UseExtra(player, ItemType.Teleporter, reload - 1));
        Assert.Equal(HangarError.None, map.UseExtra(player, ItemType.Teleporter, reload));
    }

    [Fact]
    public void Only_a_fitted_teleporter_works_it_has_no_levels_and_dying_cancels_it()
    {
        var (bare, pilot) = Setup(teleporter: false);
        Assert.Equal(HangarError.NoExtra, bare.UseExtra(pilot, ItemType.Teleporter, 0));

        var (map, player) = Setup();
        Assert.Equal(HangarError.NotAllowed, HangarRules.Upgrade(player.Hangar!, player.Hangar!.Items.Last().Id).Error);
        map.UseExtra(player, ItemType.Teleporter, 0);
        map.Damage(player, player.Hull + player.Shield + 1, null, 1000);
        Run(map, 1000, HangarRules.TeleportDelayMs + 1000);
        Assert.Empty(_events.Teleports);
    }
}
