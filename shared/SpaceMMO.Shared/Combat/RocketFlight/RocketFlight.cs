using System.Numerics;

namespace SpaceMMO.Shared.Combat;

/// <summary>
/// How a guided rocket flies, the same on the server (which decides when it hits) and the client (which draws it):
/// it leaves at a launch angle off the line to its target (to the right, the left or straight ahead; a salvo fans
/// out), then turns towards where the target is now, slowly at first and ever faster with age and nearness. It never
/// turns slower than it must to curve straight into the target (<see cref="MustTurnShare"/> times the rate of the arc
/// from where it is through the target), so it never circles round it. Speed is <see cref="CombatMath.RocketSpeed"/>. Angles are in the game's plane,
/// in degrees; the launch angles come from a seed the server sends (<c>RocketPacket.Seed</c>).
/// </summary>
public static class RocketFlight
{
    /// <summary>The widest launch angle off the line to the target, either way (degrees).</summary>
    public const float MaxLaunchAngle = 100f;
    /// <summary>The rockets of a salvo leave this long (ms) one after another, each from where its ship is then.</summary>
    public const int SalvoGapMs = 60;
    /// <summary>Turn rate at launch (degrees per second)...</summary>
    public const float BaseTurnRate = 110f;
    /// <summary>...growing by this much every second of flight...</summary>
    public const float TurnRateGrowth = 320f;
    /// <summary>...and up to three times as fast within this distance (m) of the target.</summary>
    public const float CloseRange = 20f;
    /// <summary>
    /// At least this many times the turn rate of the circle arc that would take the rocket from where it flies straight
    /// into the target, so the arc it flies is always tighter than the one it needs and it closes in.
    /// </summary>
    public const float MustTurnShare = 1.6f;

    /// <summary>
    /// The launch angle of rocket <paramref name="index"/> of <paramref name="count"/> fired together: one rocket
    /// anywhere in the fan; a salvo spread over it, each with a little jitter, in a mixed order.
    /// </summary>
    public static float LaunchAngle(int seed, int index, int count)
    {
        var u = Unit(seed, index);
        if (count <= 1) return (u * 2f - 1f) * MaxLaunchAngle;
        var slot = (index * 7 + seed) % count; // a mixed order, so the salvo does not sweep from one side
        var width = 2f * MaxLaunchAngle / count;
        return -MaxLaunchAngle + (slot + 0.5f) * width + (u - 0.5f) * width * 0.6f;
    }

    /// <summary>The heading a rocket leaves with: the line to the target turned by the launch angle.</summary>
    public static Vector2 LaunchHeading(Vector2 from, Vector2 target, float angle)
    {
        var toward = target - from;
        var forward = toward.LengthSquared() > 0.0001f ? Vector2.Normalize(toward) : new Vector2(0f, -1f);
        return Turn(forward, angle * MathF.PI / 180f);
    }

    /// <summary>
    /// Flies a rocket for <paramref name="seconds"/>: turns its heading towards <paramref name="target"/> (at most
    /// the turn rate for its <paramref name="age"/> and distance) and moves it along. Returns the new place and heading.
    /// </summary>
    public static (Vector2 Position, Vector2 Heading) Step(Vector2 position, Vector2 heading, Vector2 target, float age, float seconds)
    {
        var toward = target - position;
        var distance = toward.Length();
        if (distance > 0.001f)
        {
            var want = toward / distance;
            var rate = BaseTurnRate + TurnRateGrowth * age;
            if (distance < CloseRange) rate *= 1f + 2f * (CloseRange - distance) / CloseRange;
            var off = MathF.Atan2(heading.X * want.Y - heading.Y * want.X, Vector2.Dot(heading, want));
            // The arc through the target turns at 2·v·sin(off)/d; past 90° off it would lead away first, so as if 90°.
            var sine = MathF.Abs(off) >= MathF.PI / 2f ? 1f : MathF.Abs(MathF.Sin(off));
            var must = MustTurnShare * 2f * CombatMath.RocketSpeed * sine / distance;
            var most = MathF.Max(rate * MathF.PI / 180f, must) * seconds;
            heading = Vector2.Normalize(Turn(heading, Math.Clamp(off, -most, most)));
        }
        return (position + heading * CombatMath.RocketSpeed * seconds, heading);
    }

    private static Vector2 Turn(Vector2 v, float radians)
    {
        var (sin, cos) = MathF.SinCos(radians);
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    /// <summary>A number in [0, 1) from the seed and index, the same everywhere (no <see cref="Random"/>).</summary>
    private static float Unit(int seed, int index)
    {
        var hash = (uint)seed * 2654435761u ^ (uint)(index + 1) * 2246822519u;
        hash ^= hash >> 15;
        hash *= 2654435761u;
        hash ^= hash >> 13;
        return (hash & 0xFFFFFF) / (float)0x1000000;
    }
}
