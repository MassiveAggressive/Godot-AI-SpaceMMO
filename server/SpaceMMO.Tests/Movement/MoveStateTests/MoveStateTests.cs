using System.Numerics;
using SpaceMMO.Shared.Movement;

namespace SpaceMMO.Tests;

public class MoveStateTests
{
    // 300 m at 30 m/s: 10 seconds, starting at t = 1000 ms.
    private static readonly MoveState Trip = new(new Vector2(0, 0), new Vector2(300, 0), 30f, 1000);

    [Fact]
    public void Duration_and_arrival()
    {
        Assert.Equal(10_000.0, Trip.DurationMs, 3);
        Assert.Equal(11_000L, Trip.ArrivalTimeMs);
    }

    [Theory]
    [InlineData(0, 0f)]        // before the start: still at From
    [InlineData(1000, 0f)]
    [InlineData(6000, 150f)]   // halfway
    [InlineData(11000, 300f)]
    [InlineData(50000, 300f)]  // long after arrival: stays at To
    public void Position_follows_time(double timeMs, float expectedX)
    {
        var position = Trip.PositionAt(timeMs);
        Assert.Equal(expectedX, position.X, 3);
        Assert.Equal(0f, position.Y);
    }

    [Fact]
    public void Is_moving_only_during_the_trip()
    {
        Assert.True(Trip.IsMovingAt(5000));
        Assert.False(Trip.IsMovingAt(11_000));
    }

    [Fact]
    public void Stationary_state_stays_put()
    {
        var still = MoveState.Stationary(new Vector2(5, 6), 100);
        Assert.Equal(new Vector2(5, 6), still.PositionAt(99_999));
        Assert.Equal(0.0, still.DurationMs);
        Assert.False(still.IsMovingAt(100));
        Assert.Equal(Vector2.Zero, still.Direction);
    }

    [Fact]
    public void Direction_is_a_unit_vector()
    {
        var diagonal = new MoveState(Vector2.Zero, new Vector2(3, 4), 10f, 0);
        Assert.Equal(1f, diagonal.Direction.Length(), 5);
        Assert.Equal(0.6f, diagonal.Direction.X, 5);
    }

    [Fact]
    public void A_smooth_move_speeds_up_cruises_and_slows_down_onto_its_end()
    {
        // 300 m, cruise 30 m/s, 10 m/s² from standing: 3 s up (45 m), 7 s cruising (210 m), 3 s down (45 m).
        var move = new MoveState(Vector2.Zero, new Vector2(300, 0), 30f, 0, StartSpeed: 0f, Accel: 10f);
        Assert.Equal(13_000, move.DurationMs, 1);
        Assert.Equal(0f, move.SpeedAt(0), 3);
        Assert.Equal(15f, move.SpeedAt(1500), 3);
        Assert.Equal(30f, move.SpeedAt(6000), 3);
        Assert.Equal(15f, move.SpeedAt(11_500), 3);
        Assert.Equal(45f, move.PositionAt(3000).X, 2);
        Assert.Equal(255f, move.PositionAt(10_000).X, 2);
        Assert.Equal(new Vector2(300, 0), move.PositionAt(13_000));
        Assert.False(move.IsMovingAt(13_000));
    }

    [Fact]
    public void A_short_smooth_move_never_reaches_its_cruise()
    {
        // 40 m at 10 m/s²: up for 2 s to 20 m/s, down for 2 s.
        var move = new MoveState(Vector2.Zero, new Vector2(40, 0), 30f, 0, Accel: 10f);
        Assert.Equal(4000, move.DurationMs, 1);
        Assert.Equal(20f, move.SpeedAt(2000), 3);
        Assert.Equal(20f, move.PositionAt(2000).X, 2);
    }

    [Fact]
    public void A_smooth_move_goes_on_from_the_speed_it_has()
    {
        var move = new MoveState(Vector2.Zero, new Vector2(300, 0), 30f, 0, StartSpeed: 30f, Accel: 10f);
        Assert.Equal(30f, move.SpeedAt(0), 3);
        Assert.Equal(30f, move.PositionAt(1000).X, 2);
        // Too fast to stop on a short trip: it brakes harder, still ending right on its end.
        var tight = new MoveState(Vector2.Zero, new Vector2(10, 0), 30f, 0, StartSpeed: 30f, Accel: 10f);
        Assert.Equal(new Vector2(10, 0), tight.PositionAt(tight.ArrivalTimeMs));
        Assert.True(tight.PositionAt(tight.ArrivalTimeMs - 50).X <= 10f);
    }
}
