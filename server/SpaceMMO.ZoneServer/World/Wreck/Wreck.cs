using System.Numerics;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// What is left of a player's destroyed ship. Everyone on the map sees it, and it is whoever's takes it first
/// (<see cref="Map.CollectLoot"/>; its id is from the same counter as <see cref="Loot"/>'s); after <see cref="Map.WreckLifetimeMs"/>
/// it is gone. Kept only here: it does not outlive the server.
/// </summary>
public sealed class Wreck
{
    public required int Id { get; init; }
    /// <summary>The pilot whose ship it was.</summary>
    public required string PilotName { get; init; }
    public required ShipType Ship { get; init; }
    public required Vector2 Position { get; init; }
    public required long ExpiresMs { get; init; }
    public required Wreckage Contents { get; init; }
}
