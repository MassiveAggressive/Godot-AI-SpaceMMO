using System.Numerics;
using LiteNetLib.Utils;

namespace SpaceMMO.Shared.Movement;

/// <summary>
/// Straight-line movement from <see cref="From"/> to <see cref="To"/>, starting at <see cref="StartTimeMs"/> (server
/// time). The position at any moment follows from these values, so the server only sends a new state when the course
/// changes, and client and server compute the same positions.
/// <para>
/// Without <see cref="Accel"/> (ships) it flies at <see cref="Speed"/> all the way. With it (the pet) it changes from
/// <see cref="StartSpeed"/> to <see cref="Speed"/> at that rate (m/s²), cruises, and slows down at the same rate to stop
/// right on <see cref="To"/>: a smooth start and stop. A course too short to brake from <see cref="StartSpeed"/> in
/// brakes harder, so it still stops on <see cref="To"/>.
/// </para>
/// </summary>
public readonly record struct MoveState(Vector2 From, Vector2 To, float Speed, long StartTimeMs, float StartSpeed = 0f,
    float Accel = 0f)
{
    public static MoveState Stationary(Vector2 position, long timeMs) => new(position, position, 0f, timeMs);

    /// <summary>How long the trip takes, in milliseconds; 0 when standing still.</summary>
    public double DurationMs => Profile().TotalS * 1000.0;

    public long ArrivalTimeMs => StartTimeMs + (long)Math.Ceiling(DurationMs);

    public Vector2 PositionAt(double timeMs)
    {
        var profile = Profile();
        if (profile.TotalS <= 0.0) return To;
        var seconds = (timeMs - StartTimeMs) / 1000.0;
        if (seconds <= 0.0) return From;
        if (seconds >= profile.TotalS) return To;
        var share = profile.DistanceAt(seconds) / profile.Length;
        return Vector2.Lerp(From, To, (float)Math.Clamp(share, 0.0, 1.0));
    }

    /// <summary>How fast it flies at <paramref name="timeMs"/> (m/s): 0 before it sets off and once there.</summary>
    public float SpeedAt(double timeMs)
    {
        var profile = Profile();
        var seconds = (timeMs - StartTimeMs) / 1000.0;
        if (profile.TotalS <= 0.0 || seconds < 0.0 || seconds >= profile.TotalS) return 0f;
        return (float)profile.SpeedAt(seconds);
    }

    public bool IsMovingAt(double timeMs) => DurationMs > 0.0 && timeMs < StartTimeMs + DurationMs;

    /// <summary>Unit vector of travel, or zero when standing still.</summary>
    public Vector2 Direction => From == To ? Vector2.Zero : Vector2.Normalize(To - From);

    /// <summary>
    /// The trip in three phases: from the start speed to the peak (T1), at the peak (T2), braking to a stop (T3; at
    /// <see cref="Brake"/>, which is <see cref="Accel"/> unless the trip is too short for it).
    /// </summary>
    private Trip Profile()
    {
        var length = (double)Vector2.Distance(From, To);
        if (length <= 0.0 || Speed <= 0f) return default;
        if (Accel <= 0f) return new Trip(length, Speed, Speed, 0, length / Speed, 0, 0);
        double a = Accel, v0 = Math.Max(0f, StartSpeed), cruise = Speed;
        if (length < v0 * v0 / (2 * a))
        {
            // Too short to brake at the usual rate: brake harder all the way.
            var brake = v0 * v0 / (2 * length);
            return new Trip(length, v0, v0, 0, 0, v0 / brake, brake);
        }
        // Up to the cruise speed (or down to it), unless the trip is too short to reach it.
        var peak = v0 <= cruise ? Math.Min(cruise, Math.Sqrt((2 * a * length + v0 * v0) / 2)) : cruise;
        var t1 = Math.Abs(peak - v0) / a;
        var d1 = (v0 + peak) / 2 * t1;
        var t3 = peak / a;
        var d3 = peak / 2 * t3;
        var t2 = peak > 0 ? Math.Max(0, length - d1 - d3) / peak : 0;
        return new Trip(length, v0, peak, t1, t2, t3, a);
    }

    /// <summary>A trip's speeds and phase lengths (seconds).</summary>
    private readonly record struct Trip(double Length, double V0, double Peak, double T1, double T2, double T3, double Brake)
    {
        public double TotalS => T1 + T2 + T3;

        public double SpeedAt(double t)
        {
            if (t < T1) return V0 + (Peak - V0) * (t / T1);
            if (t < T1 + T2) return Peak;
            return Math.Max(0, Peak - Brake * (t - T1 - T2));
        }

        public double DistanceAt(double t)
        {
            if (t < T1) return V0 * t + (Peak - V0) / T1 * t * t / 2;
            var d1 = (V0 + Peak) / 2 * T1;
            if (t < T1 + T2) return d1 + Peak * (t - T1);
            var tb = Math.Min(t - T1 - T2, T3);
            return d1 + Peak * T2 + Peak * tb - Brake * tb * tb / 2;
        }
    }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(From.X);
        writer.Put(From.Y);
        writer.Put(To.X);
        writer.Put(To.Y);
        writer.Put(Speed);
        writer.Put(StartTimeMs);
        // Ships fly at one speed: one byte says so; the pet's smooth start and stop take two numbers more.
        var smooth = Accel > 0f;
        writer.Put(smooth);
        if (!smooth) return;
        writer.Put(StartSpeed);
        writer.Put(Accel);
    }

    public static MoveState Read(NetDataReader reader)
    {
        var from = new Vector2(reader.GetFloat(), reader.GetFloat());
        var to = new Vector2(reader.GetFloat(), reader.GetFloat());
        var speed = reader.GetFloat();
        var start = reader.GetLong();
        return reader.GetBool()
            ? new MoveState(from, to, speed, start, reader.GetFloat(), reader.GetFloat())
            : new MoveState(from, to, speed, start);
    }
}
