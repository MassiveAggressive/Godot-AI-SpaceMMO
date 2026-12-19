using System.Numerics;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// One ore crystal lying in an ore field (<see cref="OreField"/>) for anyone to pick up: the first ship sent onto it
/// (<see cref="Map.CollectOre"/>) that gets within <see cref="Map.LootPickupRange"/> takes it.
/// </summary>
public sealed class Ore
{
    public required int Id { get; init; }
    public required MaterialType Type { get; init; }
    public required Vector2 Position { get; init; }
    /// <summary>The field it grew in.</summary>
    public required OreField Field { get; init; }
}
