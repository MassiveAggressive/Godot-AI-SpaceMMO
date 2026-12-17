using System.Numerics;
using SpaceMMO.Shared.Economy;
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
        public long LastConfigSwitchMs { get; set; }
        public long LastBoostTickMs { get; set; }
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
        var hangar = HangarState.CreateStarter(credits: 10_000_000);
        if (pet)
        {
            HangarRules.BuyPet(hangar);
            hangar.Pet!.Out = true;
        }
        var ship = map.SpawnPlayerShip("Alpha", OldNow, new Vector2(1000, 600), hangar);
        return (map, ship, new FakeSession());
    }

    private ShipCarry Move(ShipCarry carry, bool otherProcess) =>
        otherProcess ? ShipCarry.Deserialize(carry.Serialize())! : carry;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cooldowns_effects_and_damage_go_along_less_the_time_on_the_way(bool otherProcess)
    {
        var (oldMap, ship, session) = Pilot(pet: true);
        ship.Hull = 1234;
        ship.Shield = 56;
        ship.ConfigShield[1] = 789; // the other configuration's shield
        ship.NextRocketMs = OldNow + 2000;
        ship.NextLoadMs = OldNow + 1500;
        ship.NextMineMs = OldNow + 5000;
        ship.NextTeleportMs = OldNow + 60_000;
        ship.LoadedRocket = AmmoType.Rocket2;
        ship.SlowFactor = 0.5f;
        ship.SlowUntilMs = OldNow + 4000;
        ship.LastDamagedMs = OldNow - 1000;
        ship.TeleportMapId = MapCatalog.IdOf(1, 8);
        ship.TeleportAtMs = OldNow + 3000;
        oldMap.PetOf(ship)!.Hull = 999;
        session.LastConfigSwitchMs = OldNow - 2000;
        session.LastBoostTickMs = OldNow - 400;
        session.SellUnlocked = true;

        var carry = Move(ShipCarry.Take(session, ship, oldMap, OldNow, keepHealth: true, UtcThen), otherProcess);
        oldMap.RemovePlayerShip(ship);

        var newMap = new Map(_events, new Random(2), definition: MapCatalog.Get(MapCatalog.IdOf(1, 3)));
        var arrived = newMap.SpawnPlayerShip("Alpha", NewNow, new Vector2(100, 100), ship.Hangar, health: carry.Health);
        var newSession = new FakeSession();
        carry.ApplyTo(newSession, arrived, newMap, NewNow, UtcThen + OnTheWay);

        Assert.Equal(1234, arrived.Hull);
        Assert.Equal(56, arrived.Shield);
        Assert.Equal(789, arrived.ConfigShield[1]);
        Assert.Equal(NewNow + 2000 - OnTheWay, arrived.NextRocketMs);
        Assert.Equal(NewNow + 1500 - OnTheWay, arrived.NextLoadMs);
        Assert.Equal(NewNow + 5000 - OnTheWay, arrived.NextMineMs);
        Assert.Equal(NewNow + 60_000 - OnTheWay, arrived.NextTeleportMs);
        Assert.Equal(AmmoType.Rocket2, arrived.LoadedRocket);
        Assert.Equal(0.5f, arrived.SlowFactor);
        Assert.Equal(NewNow + 4000 - OnTheWay, arrived.SlowUntilMs);
        Assert.Equal(NewNow - 1000 - OnTheWay, arrived.LastDamagedMs);
        Assert.Equal(MapCatalog.IdOf(1, 8), arrived.TeleportMapId);
        Assert.Equal(NewNow + 3000 - OnTheWay, arrived.TeleportAtMs);
        Assert.Equal(999, newMap.PetOf(arrived)!.Hull);
        Assert.Equal(NewNow - 2000 - OnTheWay, newSession.LastConfigSwitchMs);
        Assert.Equal(NewNow - 400 - OnTheWay, newSession.LastBoostTickMs);
        Assert.True(newSession.SellUnlocked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void What_was_ready_stays_ready_and_what_runs_out_on_the_way_is_over(bool otherProcess)
    {
        var (oldMap, ship, session) = Pilot(pet: false);
        ship.NextRocketMs = 0; // never fired
        ship.NextLoadMs = 0; // not loading
        ship.NextMineMs = OldNow - 10_000; // long ready
        ship.SlowFactor = 0.5f;
        ship.SlowUntilMs = OldNow + 100; // runs out on the way

        var carry = Move(ShipCarry.Take(session, ship, oldMap, OldNow, keepHealth: true, UtcThen), otherProcess);
        var newMap = new Map(_events, new Random(2), definition: MapCatalog.Get(MapCatalog.IdOf(1, 3)));
        var arrived = newMap.SpawnPlayerShip("Alpha", NewNow, null, ship.Hangar, health: carry.Health);
        carry.ApplyTo(new FakeSession(), arrived, newMap, NewNow, UtcThen + OnTheWay);

        Assert.Equal(0, arrived.NextRocketMs);
        Assert.Equal(0, arrived.NextLoadMs);
        Assert.True(arrived.NextMineMs <= NewNow);
        Assert.Equal(1f, arrived.SlowFactor);
        Assert.Equal(0, arrived.SlowUntilMs);
    }

    [Fact]
    public void A_respawn_comes_repaired_but_keeps_its_cooldowns()
    {
        var (oldMap, ship, session) = Pilot(pet: false);
        ship.Hull = 10;
        ship.NextMineMs = OldNow + 5000;
        var carry = ShipCarry.Deserialize(ShipCarry.Take(session, ship, oldMap, OldNow, keepHealth: false, UtcThen).Serialize())!;
        Assert.Null(carry.Health);

        var newMap = new Map(_events, new Random(2), definition: MapCatalog.Get(MapCatalog.IdOf(1, 1)));
        var arrived = newMap.SpawnPlayerShip("Alpha", NewNow, null, ship.Hangar, health: carry.Health);
        carry.ApplyTo(new FakeSession(), arrived, newMap, NewNow, UtcThen);
        Assert.Equal(arrived.Stats.MaxHull, arrived.Hull);
        Assert.Equal(NewNow + 5000, arrived.NextMineMs);
    }

    [Fact]
    public void A_carry_that_does_not_read_is_none() =>
        Assert.Null(ShipCarry.Deserialize("not json"));
}
