using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

/// <summary>
/// What a pilot carries to its next map besides the database (<see cref="ShipCarry"/>): the same on a map of this
/// process and, through the handover ticket, on one of another process whose clock differs.
/// </summary>
public class ShipCarryTests
{
    private readonly RecordingMapEvents _events = new();

    private sealed class FakeSession : ICarrySession
    {
        public bool SellUnlocked { get; set; }
    }

    /// <summary>The old map's clock, the new map's (another process starts at another time) and the time on the way.</summary>
    private const long OldNow = 500_000;
    private const long NewNow = 20_000;
    private const long UtcThen = 1_800_000_000_000;
    private const long OnTheWay = 300;

    private (Map map, ShipEntity ship, FakeSession session) Pilot(bool pet)
    {
        var map = new Map(_events, new Random(1), definition: MapCatalog.Get(MapCatalog.IdOf(1, 2)));
        var hangar = Hangars.VeteranWithHelpers(credits: 10_000_000);
        if (pet)
        {
            HangarRules.BuyPet(hangar);
            HangarRules.SetShipPet(hangar, hangar.Pets[^1].Id, true);
            hangar.ActivePet!.Out = true;
        }
        var ship = map.SpawnPlayerShip("Alpha", OldNow, new Vector2(1000, 600), hangar);
        return (map, ship, new FakeSession());
    }

    private ShipCarry Move(ShipCarry carry, bool otherProcess) =>
        otherProcess ? ShipCarry.Deserialize(carry.Serialize())! : carry;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cooldowns_and_damage_go_along_less_the_time_on_the_way(bool otherProcess)
    {
        var (oldMap, ship, session) = Pilot(pet: true);
        ship.Hull = 1234;
        ship.Shield = 56;
        ship.NextRocketMs = OldNow + 2000;
        ship.LoadedRocket = AmmoType.Rocket2;
        ship.ShieldRepairXp = 1.25;
        ship.LastDamagedMs = OldNow - 1000;
        oldMap.PetOf(ship)!.Hull = 999;
        session.SellUnlocked = true;
        ship.XpLimits.Take("pilot:Beta", 5, 30, OldNow - 1000);
        ship.XpLimits.Take("gate:101:1", 5, 30, OldNow - XpLimits.WindowMs - 1); // over

        var carry = Move(ShipCarry.Take(session, ship, oldMap, OldNow, keepHealth: true, UtcThen), otherProcess);
        oldMap.RemovePlayerShip(ship);

        var newMap = new Map(_events, new Random(2), definition: MapCatalog.Get(MapCatalog.IdOf(1, 3)));
        var arrived = newMap.SpawnPlayerShip("Alpha", NewNow, new Vector2(100, 100), ship.Hangar, health: carry.Health);
        var newSession = new FakeSession();
        carry.ApplyTo(newSession, arrived, newMap, NewNow, UtcThen + OnTheWay);

        Assert.Equal(1234, arrived.Hull);
        Assert.Equal(56, arrived.Shield);
        Assert.Equal(NewNow + 2000 - OnTheWay, arrived.NextRocketMs);
        Assert.Equal(AmmoType.Rocket2, arrived.LoadedRocket);
        Assert.Equal(NewNow - 1000 - OnTheWay, arrived.LastDamagedMs);
        Assert.Equal(1.25, arrived.ShieldRepairXp);
        Assert.Equal(999, newMap.PetOf(arrived)!.Hull);
        Assert.True(newSession.SellUnlocked);
        var (source, limit) = arrived.XpLimits.Running(NewNow).Single();
        Assert.Equal("pilot:Beta", source);
        Assert.Equal(new XpLimit(5, NewNow + XpLimits.WindowMs - 1000 - OnTheWay), limit);
    }

    [Fact]
    public void A_full_carry_fits_the_handover_ticket()
    {
        var (map, ship, session) = Pilot(pet: true);
        for (var i = 0; i < 100; i++) ship.XpLimits.Take($"pilot:ĞÜŞİÖÇğüşıöçĞÜŞİ{i:000}", 12.3456, 30, OldNow);
        var carry = ShipCarry.Take(session, ship, map, OldNow, keepHealth: true, UtcThen);
        Assert.True(carry.Serialize().Length * 4 / 3 < NetConfig.MaxTicketLength - 1000);
    }

    [Theory]
    [InlineData(0, false)] // never fired
    [InlineData(0, true)]
    [InlineData(OldNow - 10_000, false)] // long ready
    [InlineData(OldNow - 10_000, true)]
    [InlineData(OldNow + 100, true)] // loaded on the way
    public void What_was_ready_stays_ready_and_what_runs_out_on_the_way_is_over(long rocketMs, bool otherProcess)
    {
        var (oldMap, ship, session) = Pilot(pet: false);
        ship.NextRocketMs = rocketMs;

        var carry = Move(ShipCarry.Take(session, ship, oldMap, OldNow, keepHealth: true, UtcThen), otherProcess);
        var newMap = new Map(_events, new Random(2), definition: MapCatalog.Get(MapCatalog.IdOf(1, 3)));
        var arrived = newMap.SpawnPlayerShip("Alpha", NewNow, null, ship.Hangar, health: carry.Health);
        carry.ApplyTo(new FakeSession(), arrived, newMap, NewNow, UtcThen + OnTheWay);

        Assert.True(arrived.NextRocketMs <= NewNow);
    }

    [Fact]
    public void A_respawn_comes_repaired_but_keeps_its_cooldowns()
    {
        var (oldMap, ship, session) = Pilot(pet: false);
        ship.Hull = 10;
        ship.NextRocketMs = OldNow + 5000;
        var carry = ShipCarry.Deserialize(ShipCarry.Take(session, ship, oldMap, OldNow, keepHealth: false, UtcThen).Serialize())!;
        Assert.Null(carry.Health);

        var newMap = new Map(_events, new Random(2), definition: MapCatalog.Get(MapCatalog.IdOf(1, 1)));
        var arrived = newMap.SpawnPlayerShip("Alpha", NewNow, null, ship.Hangar, health: carry.Health);
        carry.ApplyTo(new FakeSession(), arrived, newMap, NewNow, UtcThen);
        Assert.Equal(arrived.Stats.MaxHull, arrived.Hull);
        Assert.Equal(NewNow + 5000, arrived.NextRocketMs);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_a_ship_that_comes_by_warp_shows_its_arrival(bool warped)
    {
        var (oldMap, ship, session) = Pilot(pet: false);
        var carry = Move(ShipCarry.Take(session, ship, oldMap, OldNow, keepHealth: true, UtcThen) with { Warped = warped }, otherProcess: true);
        var newMap = new Map(_events, new Random(2), definition: MapCatalog.Get(MapCatalog.IdOf(1, 3)));
        var arrived = newMap.SpawnPlayerShip("Alpha", NewNow, null, ship.Hangar, health: carry.Health);
        carry.ApplyTo(new FakeSession(), arrived, newMap, NewNow, UtcThen + OnTheWay);
        Assert.Equal(warped, NewNow - arrived.ArrivedMs < WarpRules.ArrivalMs);
    }

    [Fact]
    public void A_carry_that_does_not_read_is_none() =>
        Assert.Null(ShipCarry.Deserialize("not json"));
}
