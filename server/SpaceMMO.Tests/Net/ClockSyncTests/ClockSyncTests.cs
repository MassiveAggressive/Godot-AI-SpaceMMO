using SpaceMMO.Shared.Net;

namespace SpaceMMO.Tests;

public class ClockSyncTests
{
    [Fact]
    public void Symmetric_round_trip_gives_exact_offset()
    {
        // Server clock is 10 000 ms ahead; 40 ms each way.
        var sync = new ClockSync();
        sync.AddSample(localSendMs: 1000, serverTimeMs: 11_040, localReceiveMs: 1080);

        Assert.True(sync.HasValue);
        Assert.Equal(10_000.0, sync.OffsetMs, 3);
        Assert.Equal(80.0, sync.RttMs, 3);
        Assert.Equal(12_000.0, sync.ServerTimeMs(2000), 3);
    }

    [Fact]
    public void Lowest_rtt_sample_wins()
    {
        var sync = new ClockSync();
        sync.AddSample(1000, 11_040, 1080);   // rtt 80, offset 10 000
        sync.AddSample(2000, 12_300, 2400);   // rtt 400 with asymmetric delay: offset 10 100, ignored
        Assert.Equal(10_000.0, sync.OffsetMs, 3);

        sync.AddSample(3000, 13_010, 3020);   // rtt 20: offset 10 000
        Assert.Equal(20.0, sync.RttMs, 3);
    }

    [Fact]
    public void Initial_estimate_is_replaced_by_the_first_round_trip()
    {
        var sync = new ClockSync();
        sync.SetInitial(serverTimeMs: 10_500, localReceiveMs: 500, oneWayDelayMs: 50);
        Assert.Equal(10_050.0, sync.OffsetMs, 3);

        sync.SetInitial(99_999, 0, 0); // ignored once set
        Assert.Equal(10_050.0, sync.OffsetMs, 3);

        sync.AddSample(1000, 11_040, 1080);
        Assert.Equal(10_000.0, sync.OffsetMs, 3);
    }

    [Fact]
    public void Negative_round_trip_is_ignored()
    {
        var sync = new ClockSync();
        sync.AddSample(2000, 5000, 1000);
        Assert.False(sync.HasValue);
    }
}
