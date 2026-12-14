using System.Numerics;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Materials an NPC left behind for the player that killed it (<see cref="OwnerId"/>, a ship id). The owner collects
/// them by flying within <see cref="Map.LootPickupRange"/>; after <see cref="Map.LootLifetimeMs"/> they are gone.
/// </summary>
public sealed class Loot
{
    public required int Id { get; init; }
    public required int OwnerId { get; init; }
    public required Vector2 Position { get; init; }
    public required long ExpiresMs { get; init; }
    public required IReadOnlyDictionary<MaterialType, int> Materials { get; init; }
}
