using System.Numerics;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.ZoneServer;

namespace SpaceMMO.Tests;

public class InterestManagerTests : IInterestEvents
{
    private static readonly InterestSettings Settings = new(ViewRadius: 100f, ExitRadius: 150f, MaxVisible: 3,
        VisibleBonus: 20f, RefreshSlices: 1);

    private readonly Dictionary<int, ShipEntity> _ships = new();
    private readonly List<string> _log = new();
    private readonly InterestManager _interest;
    private int _nextId = 1;

    public InterestManagerTests() =>
        _interest = new InterestManager(this, id => _ships.GetValueOrDefault(id), Settings);

    public void Entered(Observer observer, ShipEntity ship) => _log.Add($"enter {observer.Ship!.Id}:{ship.Id}");
    public void Left(Observer observer, ShipEntity ship) => _log.Add($"leave {observer.Ship!.Id}:{ship.Id}");

    private ShipEntity Ship(float x, float y, EntityKind kind = EntityKind.Npc)
    {
        var ship = new ShipEntity(_nextId++, kind, kind == EntityKind.Npc ? ShipType.Drifter : ShipType.Starter,
            "S", MoveState.Stationary(new Vector2(x, y), 0));
        _ships.Add(ship.Id, ship);
        _interest.ShipAppeared(ship, 0);
        return ship;
    }

    private Observer Player(float x, float y)
    {
        var observer = new Observer { Ship = Ship(x, y, EntityKind.PlayerShip) };
        _interest.AddObserver(observer, 0);
        return observer;
    }

    private static int[] Ids(Observer observer) => observer.VisibleShips.Select(s => s.Id).Order().ToArray();

    private void Teleport(ShipEntity ship, float x, float y) => ship.Move = MoveState.Stationary(new Vector2(x, y), 0);

    [Fact]
    public void Sees_own_ship_and_ships_in_view_only()
    {
        var near = Ship(550, 500);
        var far = Ship(800, 500);
        var player = Player(500, 500);

        Assert.Equal(new[] { near.Id, player.Ship!.Id }, Ids(player));
        Assert.DoesNotContain($"enter {player.Ship.Id}:{far.Id}", _log);
        Assert.Contains(player, near.Observers);
    }

    [Fact]
    public void Ship_spawning_nearby_is_shown_at_once()
    {
        var player = Player(500, 500);
        var npc = Ship(520, 500);
        Assert.Contains(npc, player.VisibleShips);
        Assert.Contains($"enter {player.Ship!.Id}:{npc.Id}", _log);
    }

    [Fact]
    public void Leaving_needs_the_larger_exit_radius()
    {
        var player = Player(500, 500);
        var npc = Ship(550, 500);

        Teleport(npc, 620, 500); // 120 m: outside view, inside exit
        _interest.Update(_ships.Values, 0);
        Assert.Contains(npc, player.VisibleShips);

        Teleport(npc, 700, 500); // 200 m: outside exit
        _interest.Update(_ships.Values, 0);
        Assert.DoesNotContain(npc, player.VisibleShips);
        Assert.Contains($"leave {player.Ship!.Id}:{npc.Id}", _log);
        Assert.Empty(npc.Observers);

        Teleport(npc, 620, 500); // back to 120 m: not in view yet when coming from outside
        _interest.Update(_ships.Values, 0);
        Assert.DoesNotContain(npc, player.VisibleShips);
    }

    [Fact]
    public void Crowd_is_capped_to_the_nearest()
    {
        var player = Player(500, 500);
        var ships = new[] { Ship(590, 500), Ship(510, 500), Ship(580, 500), Ship(520, 500), Ship(530, 500) };
        _interest.Update(_ships.Values, 0);

        // Own ship plus the 3 nearest (510, 520, 530).
        Assert.Equal(new[] { player.Ship!.Id, ships[1].Id, ships[3].Id, ships[4].Id }.Order(), Ids(player));
    }

    [Fact]
    public void Locked_target_stays_visible_at_any_distance()
    {
        var player = Player(500, 500);
        var npc = Ship(550, 500);
        player.Ship!.TargetId = npc.Id;

        Teleport(npc, 1500, 500);
        _interest.Update(_ships.Values, 0);
        Assert.Contains(npc, player.VisibleShips);
    }

    [Fact]
    public void Gone_ship_is_dropped_without_a_leave_event()
    {
        var player = Player(500, 500);
        var npc = Ship(550, 500);

        _interest.ShipGone(npc);
        Assert.DoesNotContain(npc, player.VisibleShips);
        Assert.DoesNotContain($"leave {player.Ship!.Id}:{npc.Id}", _log);
    }

    [Fact]
    public void Removed_observer_is_forgotten_by_every_ship()
    {
        var npc = Ship(550, 500);
        var player = Player(500, 500);

        _interest.RemoveObserver(player);
        Assert.Empty(npc.Observers);
        Assert.Empty(player.VisibleShips);
        Assert.Equal(0, _interest.ObserverCount);
    }

    [Fact]
    public void Two_players_far_apart_do_not_see_each_other()
    {
        var a = Player(200, 200);
        var b = Player(1500, 900);
        Assert.DoesNotContain(b.Ship!, a.VisibleShips);
        Assert.DoesNotContain(a.Ship!, b.VisibleShips);

        Teleport(b.Ship!, 250, 200);
        _interest.Update(_ships.Values, 0);
        Assert.Contains(b.Ship!, a.VisibleShips);
        Assert.Contains(a.Ship!, b.VisibleShips);
    }
}
