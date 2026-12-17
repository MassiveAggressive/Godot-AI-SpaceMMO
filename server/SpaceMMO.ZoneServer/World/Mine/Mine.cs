using System.Numerics;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A mine a player (<see cref="OwnerId"/>, a ship id) laid with its mine layer. From <see cref="ArmedAtMs"/> on, a
/// ship its owner may fight that comes within <see cref="Map.MineTriggerRadius"/> sets it off: every such ship within
/// the mine's radius takes <see cref="Damage"/> or is slowed (<see cref="AmmoCatalog"/>). Gone unused at
/// <see cref="ExpiresMs"/>, or when its owner leaves the map.
/// </summary>
public sealed class Mine
{
    public required int Id { get; init; }
    public required int OwnerId { get; init; }
    public required AmmoType Type { get; init; }
    public required Vector2 Position { get; init; }
    public required long ArmedAtMs { get; init; }
    public required long ExpiresMs { get; init; }
    /// <summary>What a blast mine does, with the mine layer's level (0 for a slowing one).</summary>
    public required int Damage { get; init; }
}
