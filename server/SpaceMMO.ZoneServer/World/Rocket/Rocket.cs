using System.Numerics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// A guided rocket in flight on a <see cref="Map"/>: each tick it flies straight at where its target is now, so it
/// always reaches it unless the target dies or leaves first, or it burns out (<see cref="ExpiresMs"/>).
/// </summary>
internal sealed class Rocket
{
    public required int AttackerId { get; init; }
    public required int TargetId { get; init; }
    public required int Damage { get; init; }
    public required long ExpiresMs { get; init; }
    public Vector2 Position { get; set; }
}
