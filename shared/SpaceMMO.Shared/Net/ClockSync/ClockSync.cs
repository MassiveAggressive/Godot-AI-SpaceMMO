namespace SpaceMMO.Shared.Net;

/// <summary>
/// Client-side estimate of the server clock. Each time sync round trip gives a sample
/// (offset = server time + RTT / 2 - local receive time); the sample with the lowest RTT among the last few is
/// used, since a short round trip leaves the least room for asymmetric delay.
/// </summary>
public sealed class ClockSync
{
    private const int Window = 8;

    private readonly Queue<(double rtt, double offset)> _samples = new();

    public bool HasValue { get; private set; }

    /// <summary>Server time minus local time, in milliseconds.</summary>
    public double OffsetMs { get; private set; }

    /// <summary>Round trip time of the sample in use.</summary>
    public double RttMs { get; private set; }

    /// <summary>
    /// Rough first estimate from a single server timestamp (e.g. the Welcome packet), used until the first
    /// round trip completes. Ignored once there is a value.
    /// </summary>
    public void SetInitial(long serverTimeMs, double localReceiveMs, double oneWayDelayMs)
    {
        if (HasValue) return;
        OffsetMs = serverTimeMs + oneWayDelayMs - localReceiveMs;
        RttMs = oneWayDelayMs * 2.0;
        HasValue = true;
    }

    public void AddSample(double localSendMs, long serverTimeMs, double localReceiveMs)
    {
        var rtt = localReceiveMs - localSendMs;
        if (rtt < 0.0) return;

        _samples.Enqueue((rtt, serverTimeMs + rtt / 2.0 - localReceiveMs));
        if (_samples.Count > Window) _samples.Dequeue();

        var best = _samples.MinBy(s => s.rtt);
        OffsetMs = best.offset;
        RttMs = best.rtt;
        HasValue = true;
    }

    public double ServerTimeMs(double localNowMs) => localNowMs + OffsetMs;
}
