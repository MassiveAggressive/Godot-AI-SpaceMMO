using System.Diagnostics;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Load figures for the log: how long ticks take, CPU, memory and bandwidth. Reported every
/// <see cref="IntervalMs"/> while players are online, to measure how far one server goes (Phase 3).
/// </summary>
public sealed class ServerStats
{
    public const long IntervalMs = 10_000;

    private readonly Process _process = Process.GetCurrentProcess();
    private long _nextReportMs = IntervalMs;
    private long _lastReportMs;
    private TimeSpan _lastCpu;
    private long _lastBytesSent;
    private long _lastBytesReceived;
    private double _tickSumMs;
    private double _tickMaxMs;
    private double _mapSumMs;
    private double _interestSumMs;
    private double _sendSumMs;
    private int _ticks;

    /// <summary>One tick's duration, split into the simulation, the visibility update and sending.</summary>
    public void AddTick(double mapMs, double interestMs, double sendMs)
    {
        var total = mapMs + interestMs + sendMs;
        _tickSumMs += total;
        _tickMaxMs = Math.Max(_tickMaxMs, total);
        _mapSumMs += mapMs;
        _interestSumMs += interestMs;
        _sendSumMs += sendMs;
        _ticks++;
    }

    public bool IsDue(long nowMs) => nowMs >= _nextReportMs;

    /// <summary>Returns a report line when one is due, else null. Byte counters are totals since start.</summary>
    public string? TryReport(long nowMs, int online, int ships, double averageVisible, long viewChanges,
        int databaseQueue, long bytesSent, long bytesReceived)
    {
        if (nowMs < _nextReportMs) return null;
        _nextReportMs = nowMs + IntervalMs;

        var seconds = Math.Max(1, nowMs - _lastReportMs) / 1000.0;
        _process.Refresh();
        var cpu = _process.TotalProcessorTime;
        var cpuPercent = (cpu - _lastCpu).TotalSeconds / seconds * 100.0;
        var sentKbPerSecond = (bytesSent - _lastBytesSent) / 1024.0 / seconds;
        var receivedKbPerSecond = (bytesReceived - _lastBytesReceived) / 1024.0 / seconds;
        var ticks = Math.Max(1, _ticks);
        var averageTick = _tickSumMs / ticks;
        var maxTick = _tickMaxMs;
        var split = $"map {_mapSumMs / ticks:F2} + view {_interestSumMs / ticks:F2} + send {_sendSumMs / ticks:F2}";

        _lastReportMs = nowMs;
        _lastCpu = cpu;
        _lastBytesSent = bytesSent;
        _lastBytesReceived = bytesReceived;
        _tickSumMs = _tickMaxMs = _mapSumMs = _interestSumMs = _sendSumMs = 0;
        _ticks = 0;

        if (online == 0) return null;
        var perPlayer = sentKbPerSecond / online;
        return $"Stats: {online} online, {ships} ships, sees {averageVisible:F0} on average, " +
               $"{viewChanges / seconds:F0} view changes/s | " +
               $"tick {averageTick:F2} ms avg ({split}), {maxTick:F1} ms max | CPU {cpuPercent:F0}% | " +
               $"memory {GC.GetTotalMemory(false) / (1024 * 1024)} MB | database queue {databaseQueue} | " +
               $"out {sentKbPerSecond:F0} KB/s ({perPlayer:F1} KB/s per player, {sentKbPerSecond * 8 / 1024:F1} Mbit/s), " +
               $"in {receivedKbPerSecond:F0} KB/s";
    }
}
