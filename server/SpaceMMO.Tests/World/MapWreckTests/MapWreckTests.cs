using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class MapWreckTests
{
    private const int TickMs = 50;
    private static readonly Vector2 Place = new(500, 300);
    private readonly RecordingMapEvents _events = new();

    /// <summary>A pilot's ship full of things is destroyed by the radiation past the edge of a map without creatures.</summary>
    private (Map Map, ShipEntity Victim, long DiedAt) Lose()
    {
        var map = new Map(_events, new Random(5), definition: MapCatalog.Get(103));
        var hangar = Hangars.Veteran(credits: 1_000_000);
        HangarRules.BuyItem(hangar, ItemType.Laser2, 12);
        StorageRules.Move(hangar, hangar.Items.Select(item => item.Id).ToArray(), [], default, Shared.Economy.Place.InShip(hangar.ActiveShip));
        var victim = map.SpawnPlayerShip("Alpha", 0, hangar: hangar);
        victim.Move = MoveState.Stationary(new Vector2(-50, 300), 0);
        long t = 0;
        while (!victim.IsDead && t < 200_000) map.Update(t += TickMs);
        Assert.True(victim.IsDead);
        return (map, victim, t);
    }

    private static ShipEntity Fly(Map map, string name, Vector2 at, long now)
    {
        var ship = map.SpawnPlayerShip(name, now, hangar: Hangars.Veteran());
        ship.Move = MoveState.Stationary(at, now);
        return ship;
    }

    [Fact]
    public void A_wreck_is_the_first_ones_who_is_sent_to_it()
    {
        var (map, victim, t) = Lose();
        var wreck = Assert.Single(map.Wrecks);
        Assert.Equal(("Alpha", ShipType.Starter), (wreck.PilotName, wreck.Ship));
        var left = wreck.Contents.Items.Count;
        Assert.InRange(left, 1, 13);
        Assert.DoesNotContain(victim.Hangar!.Items, item => item.Type == ItemType.Laser2); // no thing is in two places

        var taker = Fly(map, "Beta", wreck.Position, t);
        var before = taker.Hangar!.Items.Count;
        for (var i = 0; i < 20; i++) map.Update(t += TickMs);
        Assert.Single(map.Wrecks); // being there is not enough
        map.CollectLoot(taker, wreck.Id, t);
        for (var i = 0; i < 20; i++) map.Update(t += TickMs);
        Assert.Empty(map.Wrecks);
        Assert.Equal([wreck], _events.WrecksGone);
        Assert.Equal(before + left, taker.Hangar.Items.Count);
        Assert.Single(_events.Log, line => line.StartsWith($"wreck taken {taker.Id} "));
    }

    [Fact]
    public void What_does_not_fit_stays_for_the_next_one_and_goes_with_the_time()
    {
        var (map, _, t) = Lose();
        var wreck = map.Wrecks[0];
        var died = t;
        var left = wreck.Contents.Items.Count;
        var full = Fly(map, "Beta", wreck.Position, t);
        full.Hangar!.Materials[MaterialType.Iron] = full.Hangar.CargoRoom - ItemCatalog.Get(ItemType.Laser2).Volume; // room for one
        map.CollectLoot(full, wreck.Id, t);
        for (var i = 0; i < 20; i++) map.Update(t += TickMs);
        Assert.Equal(left - 1, wreck.Contents.Items.Count);
        Assert.Equal(1, _events.CargoFullCount);
        Assert.Equal(0, full.CollectLootId);
        Assert.Single(map.Wrecks);

        full.Move = MoveState.Stationary(Place, t);
        map.Update(died + Map.WreckLifetimeMs - TickMs);
        Assert.Single(map.Wrecks);
        map.Update(died + Map.WreckLifetimeMs);
        Assert.Empty(map.Wrecks);
    }
}
