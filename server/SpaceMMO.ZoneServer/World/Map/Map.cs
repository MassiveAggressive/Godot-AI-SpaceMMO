using System.Numerics;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Game state of one map, without any networking: the server feeds it commands and sends out what changed.
/// Times are server milliseconds.
/// </summary>
public sealed class Map
{
    private readonly Dictionary<int, ShipEntity> _ships = new();
    private readonly Random _random;
    private int _nextEntityId = 1;

    public Map(Random? random = null) => _random = random ?? new Random();

    public IReadOnlyCollection<ShipEntity> Ships => _ships.Values;

    public ShipEntity? Find(int entityId) => _ships.GetValueOrDefault(entityId);

    /// <summary>Places a new player ship at a random point near the spawn center.</summary>
    public ShipEntity SpawnPlayerShip(string name, long nowMs)
    {
        var angle = _random.NextSingle() * MathF.Tau;
        var distance = MathF.Sqrt(_random.NextSingle()) * WorldConfig.SpawnRadius;
        var position = WorldConfig.ClampToMap(
            WorldConfig.SpawnCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);

        var ship = new ShipEntity(_nextEntityId++, EntityKind.PlayerShip, name, WorldConfig.DefaultShipSpeed,
            MoveState.Stationary(position, nowMs));
        _ships.Add(ship.Id, ship);
        return ship;
    }

    public bool Remove(int entityId) => _ships.Remove(entityId);

    /// <summary>
    /// Sends the ship from where it is now toward <paramref name="target"/> (clamped to the map) and returns the
    /// new course.
    /// </summary>
    public MoveState MoveTo(ShipEntity ship, Vector2 target, long nowMs)
    {
        var from = ship.Move.PositionAt(nowMs);
        ship.Move = new MoveState(from, WorldConfig.ClampToMap(target), ship.Speed, nowMs);
        return ship.Move;
    }
}
