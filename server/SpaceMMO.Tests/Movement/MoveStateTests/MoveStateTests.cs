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
}
