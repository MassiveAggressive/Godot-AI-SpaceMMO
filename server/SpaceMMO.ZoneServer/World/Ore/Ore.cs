using System.Numerics;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// One piece of ore or crystal lying in an ore field (<see cref="OreField"/>), small or an asteroid, for anyone to mine
/// with tools (<see cref="Map.CollectOre"/>, <see cref="MiningMath"/>), any number of ships at once.
/// </summary>
public sealed class Ore
{
    public required int Id { get; init; }
    public required MaterialType Type { get; init; }
    public required Vector2 Position { get; init; }
    /// <summary>How many units it holds (<see cref="MaterialCatalog.RollOreAmount"/>); less as it is mined.</summary>
    public required int Amount { get; set; }
    /// <summary>An asteroid: holds far more than a small piece and looks different; mined the same way.</summary>
    public bool Rock { get; init; }
    /// <summary>The field it grew in.</summary>
    public required OreField Field { get; init; }
}
