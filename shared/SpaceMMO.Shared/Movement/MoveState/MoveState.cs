using System.Numerics;
using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Movement;

/// <summary>
/// Straight-line movement from <see cref="From"/> to <see cref="To"/> at <see cref="Speed"/>, starting at
/// <see cref="StartTimeMs"/> (server time). The position at any moment follows from these four values, so the
/// server only sends a new state when the course changes, and client and server compute the same positions.
/// </summary>
public readonly record struct MoveState(Vector2 From, Vector2 To, float Speed, long StartTimeMs)
{
    public static MoveState Stationary(Vector2 position, long timeMs) => new(position, position, 0f, timeMs);

    /// <summary>How long the trip takes, in milliseconds; 0 when standing still.</summary>
    public double DurationMs => Speed > 0f ? Vector2.Distance(From, To) / Speed * 1000.0 : 0.0;

    public long ArrivalTimeMs => StartTimeMs + (long)Math.Ceiling(DurationMs);

    public Vector2 PositionAt(double timeMs)
    {
        var duration = DurationMs;
        if (duration <= 0.0) return To;
        var t = Math.Clamp((timeMs - StartTimeMs) / duration, 0.0, 1.0);
        return Vector2.Lerp(From, To, (float)t);
    }

    public bool IsMovingAt(double timeMs) => DurationMs > 0.0 && timeMs < StartTimeMs + DurationMs;

    /// <summary>Unit vector of travel, or zero when standing still.</summary>
    public Vector2 Direction => From == To ? Vector2.Zero : Vector2.Normalize(To - From);

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(From.X);
        writer.Put(From.Y);
        writer.Put(To.X);
        writer.Put(To.Y);
        writer.Put(Speed);
        writer.Put(StartTimeMs);
    }

    public static MoveState Read(NetDataReader reader) => new(
        new Vector2(reader.GetFloat(), reader.GetFloat()),
        new Vector2(reader.GetFloat(), reader.GetFloat()),
        reader.GetFloat(),
        reader.GetLong());
}
