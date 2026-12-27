using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;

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
    /// <summary>What is left in the box (a full hold leaves the rest in it).</summary>
    public required Dictionary<MaterialType, int> Materials { get; init; }
    /// <summary>A blueprint copy among them (<see cref="BlueprintDrops"/>), good for that many runs; it takes room in the hold as anything else.</summary>
    public (Product Product, int Runs)? Blueprint { get; set; }
}
