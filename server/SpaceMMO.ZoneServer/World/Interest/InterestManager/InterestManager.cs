using SpaceMMO.Shared.World;
using System.Numerics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Area of interest: decides which ships each observer sees, so packets about a ship go only to the players near
/// it instead of everyone on the map. Ships move on their own between packets, so visibility is recomputed
/// regularly (<see cref="Update"/>) and changes are reported through <see cref="IInterestEvents"/>.
/// <para>
/// An observer always sees its own ship and its locked target. Other ships enter within
/// <see cref="InterestSettings.ViewRadius"/>, leave beyond <see cref="InterestSettings.ExitRadius"/>, and in a
/// crowd only the nearest <see cref="InterestSettings.MaxVisible"/> are shown.
/// </para>
/// </summary>
public sealed class InterestManager
{
    private readonly IInterestEvents _events;
    private readonly Func<int, ShipEntity?> _findShip;
    private readonly SpatialGrid _grid;
    private readonly List<Observer> _observers = new();
    private readonly Dictionary<ShipEntity, Observer> _observerOfShip = new();

    // Scratch buffers, reused to keep the refresh free of allocations.
    private readonly List<ShipEntity> _candidates = new();
    private readonly HashSet<ShipEntity> _desired = new();
    private readonly List<ShipEntity> _leaving = new();
    private ShipEntity[] _ranked = new ShipEntity[256];
    private float[] _scores = new float[256];
    private int _cursor;

    public InterestManager(IInterestEvents events, Func<int, ShipEntity?> findShip, InterestSettings? settings = null, MapDefinition? map = null)
    {
        map ??= MapCatalog.Default;
        _grid = new SpatialGrid(map.Width, map.Height);
        _events = events;
        _findShip = findShip;
        Settings = settings ?? new InterestSettings();
    }

    public InterestSettings Settings { get; }
    public int ObserverCount => _observers.Count;

    /// <summary>Ships that came into or went out of someone's view since the counter was last reset (statistics).</summary>
    public long ViewChanges { get; set; }

    /// <summary>Starts tracking an observer whose ship is on the map; it is told about everything in view at once.</summary>
    public void AddObserver(Observer observer, long nowMs)
    {
        if (observer.Ship is null) throw new InvalidOperationException("An observer needs a ship.");
        _observers.Add(observer);
        _observerOfShip[observer.Ship] = observer;
        Refresh(observer, nowMs);
    }

    /// <summary>Stops tracking (disconnect). No events: there is nobody left to tell.</summary>
    public void RemoveObserver(Observer observer)
    {
        if (!_observers.Remove(observer)) return;
        if (observer.Ship is not null) _observerOfShip.Remove(observer.Ship);
        foreach (var ship in observer.Visible) ship.Observers.Remove(observer);
        observer.Visible.Clear();
    }

    /// <summary>
    /// A ship spawned or respawned: it is shown at once to its owner and to observers close enough, rather than
    /// at their next refresh.
    /// </summary>
    public void ShipAppeared(ShipEntity ship, long nowMs)
    {
        var position = ship.PositionAt(nowMs);
        ship.ViewPosition = position;
        _grid.Place(ship, position);
        if (_observerOfShip.TryGetValue(ship, out var owner)) Show(owner, ship);

        _candidates.Clear();
        _grid.Query(position, Settings.ViewRadius, _candidates);
        foreach (var candidate in _candidates)
        {
            if (!_observerOfShip.TryGetValue(candidate, out var observer) || observer.Visible.Contains(ship)) continue;
            if (observer.Visible.Count >= Settings.MaxVisible) continue; // crowded: its next refresh decides
            if (Vector2.Distance(candidate.ViewPosition, position) <= Settings.ViewRadius)
                Show(observer, ship);
        }
    }

    /// <summary>
    /// A ship died or left the map. Its observers were sent the Death or Despawn packet, which already removes it
    /// on their side, so no <see cref="IInterestEvents.Left"/> events.
    /// </summary>
    public void ShipGone(ShipEntity ship)
    {
        _grid.Remove(ship);
        foreach (var observer in ship.Observers) observer.Visible.Remove(ship);
        ship.Observers.Clear();
    }

    /// <summary>Refreshes ship positions on the grid, then the visibility of a share of the observers.</summary>
    public void Update(IEnumerable<ShipEntity> ships, long nowMs)
    {
        foreach (var ship in ships)
        {
            if (ship.IsDead) continue;
            ship.ViewPosition = ship.PositionAt(nowMs);
            _grid.Place(ship, ship.ViewPosition);
        }

        var count = _observers.Count;
        if (count == 0) return;
        var slices = Math.Max(1, Settings.RefreshSlices);
        var perTick = (count + slices - 1) / slices;
        for (var i = 0; i < perTick; i++)
        {
            if (_cursor >= count) _cursor = 0;
            Refresh(_observers[_cursor++], nowMs);
        }
    }

    /// <summary>
    /// Recomputes what one observer sees and reports the differences. Uses the positions taken at the last
    /// <see cref="Update"/> (or spawn): computing them once per tick is much cheaper than once per observer.
    /// </summary>
    public void Refresh(Observer observer, long nowMs)
    {
        if (observer.Ship is not { } me) return;
        var center = me.IsDead ? me.PositionAt(nowMs) : me.ViewPosition;

        _candidates.Clear();
        _grid.Query(center, Settings.ExitRadius, _candidates);
        var count = 0;
        foreach (var ship in _candidates)
        {
            if (ship == me || ship.IsDead) continue;
            var distance = Vector2.Distance(center, ship.ViewPosition);
            var shown = observer.Visible.Contains(ship);
            if (distance > (shown ? Settings.ExitRadius : Settings.ViewRadius)) continue;

            if (count == _ranked.Length)
            {
                Array.Resize(ref _ranked, count * 2);
                Array.Resize(ref _scores, count * 2);
            }
            _ranked[count] = ship;
            _scores[count] = shown ? distance - Settings.VisibleBonus : distance;
            count++;
        }
        if (count > Settings.MaxVisible)
        {
            Array.Sort(_scores, _ranked, 0, count);
            count = Settings.MaxVisible;
        }

        _desired.Clear();
        for (var i = 0; i < count; i++) _desired.Add(_ranked[i]);
        if (!me.IsDead) _desired.Add(me);
        if (me.TargetId != 0 && _findShip(me.TargetId) is { IsDead: false } target) _desired.Add(target);
        Array.Clear(_ranked, 0, count); // don't keep ships alive through the buffer

        _leaving.Clear();
        foreach (var ship in observer.Visible)
            if (!_desired.Contains(ship)) _leaving.Add(ship);
        foreach (var ship in _leaving)
        {
            observer.Visible.Remove(ship);
            ship.Observers.Remove(observer);
            ViewChanges++;
            _events.Left(observer, ship);
        }
        foreach (var ship in _desired) Show(observer, ship);
    }

    private void Show(Observer observer, ShipEntity ship)
    {
        if (!observer.Visible.Add(ship)) return;
        ship.Observers.Add(observer);
        ViewChanges++;
        _events.Entered(observer, ship);
    }
}
