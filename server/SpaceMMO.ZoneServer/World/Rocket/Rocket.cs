using System.Numerics;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A guided rocket in flight on a <see cref="Map"/>: it leaves at a launch angle and turns towards where its target
/// is now (<c>RocketFlight</c>), so it always reaches it unless the target dies or leaves first, or it burns out
/// (<see cref="ExpiresMs"/>).
/// </summary>
internal sealed class Rocket
{
    public required int AttackerId { get; init; }
    public required int TargetId { get; init; }
    public required int Damage { get; init; }
    /// <summary>The launcher model it came from (it learns from the hit).</summary>
    public required ItemType Launcher { get; init; }
    public required long ExpiresMs { get; init; }
    public required long LaunchedMs { get; init; }
    /// <summary>Its chance to hit when it gets there (<see cref="Map.RocketHitChance"/>).</summary>
    public float HitChance { get; init; } = 1f;
    public Vector2 Position { get; set; }
    public Vector2 Heading { get; set; }
}
