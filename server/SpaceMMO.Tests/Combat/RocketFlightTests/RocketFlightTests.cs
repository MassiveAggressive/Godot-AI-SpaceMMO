using System.Numerics;
using SpaceMMO.Shared.Combat;

namespace SpaceMMO.Tests;

public class RocketFlightTests
{
    /// <summary>Flies a rocket at the server's tick (50 ms) and tells how long it took to hit, or null if it never did.</summary>
    private static float? FlyToHit(float angle, Vector2 targetStart, Vector2 targetVelocity) =>
        Fly(angle, targetStart, targetVelocity).Time;

    /// <summary>...and how far (radians, all turns added up) it turned on the way.</summary>
    private static (float? Time, float Turned) Fly(float angle, Vector2 targetStart, Vector2 targetVelocity)
    {
        var position = Vector2.Zero;
        var heading = RocketFlight.LaunchHeading(position, targetStart, angle);
        var turned = 0f;
        const float step = 0.05f;
        for (var age = 0f; age * 1000f < CombatMath.RocketLifetimeMs; age += step)
        {
            var target = targetStart + targetVelocity * age;
            if (Vector2.Distance(position, target) <= CombatMath.RocketSpeed * step + CombatMath.RocketHitDistance)
                return (age, turned);
            var before = heading;
            (position, heading) = RocketFlight.Step(position, heading, target, age, step);
            turned += MathF.Abs(MathF.Atan2(before.X * heading.Y - before.Y * heading.X, Vector2.Dot(before, heading)));
        }
        return (null, turned);
    }

    [Fact]
    public void Rocket_never_circles_its_target()
    {
        foreach (var velocity in new[] { Vector2.Zero, new Vector2(30f, 0f), new Vector2(0f, 30f), new Vector2(-25f, 20f) })
        foreach (var distance in new[] { 3f, 8f, 15f, 30f, 60f })
        for (var angle = -100f; angle <= 100f; angle += 10f)
        {
            var (time, turned) = Fly(angle, new Vector2(distance, 0f), velocity);
            Assert.NotNull(time);
            // Leaving 100° off and coming round to the target is at most about half a turn; a loop would be a whole one.
            Assert.True(turned < MathF.PI * 1.2f, $"{angle}° at {distance} m, target {velocity}: turned {turned} rad");
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(60f)]
    [InlineData(-100f)]
    [InlineData(100f)]
    public void Rocket_reaches_a_standing_target_from_any_launch_angle(float angle)
    {
        foreach (var distance in new[] { 5f, 20f, 60f })
        {
            var time = FlyToHit(angle, new Vector2(distance, 0f), Vector2.Zero);
            Assert.NotNull(time);
            Assert.True(time < 2.5f, $"{angle}° at {distance} m took {time} s");
        }
    }

    [Fact]
    public void Rocket_catches_a_target_running_away_or_sideways()
    {
        foreach (var velocity in new[] { new Vector2(30f, 0f), new Vector2(0f, 30f), new Vector2(-20f, 25f) })
        foreach (var angle in new[] { -100f, -40f, 0f, 70f, 100f })
            Assert.NotNull(FlyToHit(angle, new Vector2(40f, 0f), velocity));
    }

    [Fact]
    public void Launch_angles_stay_in_the_fan_and_a_salvo_spreads_over_both_sides()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var single = RocketFlight.LaunchAngle(seed, 0, 1);
            Assert.InRange(single, -RocketFlight.MaxLaunchAngle, RocketFlight.MaxLaunchAngle);
            var salvo = Enumerable.Range(0, 6).Select(i => RocketFlight.LaunchAngle(seed, i, 6)).ToArray();
            Assert.All(salvo, a => Assert.InRange(a, -RocketFlight.MaxLaunchAngle, RocketFlight.MaxLaunchAngle));
            Assert.Contains(salvo, a => a < -30f);
            Assert.Contains(salvo, a => a > 30f);
        }
        // The same seed gives the same angles (the client draws what the server flies).
        Assert.Equal(RocketFlight.LaunchAngle(1234, 2, 5), RocketFlight.LaunchAngle(1234, 2, 5));
        // Single rockets leave to both sides, not always the same one.
        var sides = Enumerable.Range(0, 100).Select(seed => MathF.Sign(RocketFlight.LaunchAngle(seed, 0, 1))).ToHashSet();
        Assert.Contains(-1, sides);
        Assert.Contains(1, sides);
    }
}
