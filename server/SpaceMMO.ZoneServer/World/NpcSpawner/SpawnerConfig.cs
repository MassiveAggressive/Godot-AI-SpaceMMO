using System.Numerics;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.ZoneServer;

/// <summary>Keeps <paramref name="Count"/> NPCs of a type inside a circle; a killed one returns after a delay.</summary>
public sealed record SpawnerConfig(ShipType Type, Vector2 Center, float Radius, int Count, int RespawnDelayMs);
