using System.Diagnostics;

namespace SpaceMMO.Bots;

/// <summary>
/// Runs many <see cref="Bot"/>s from one thread. Bots connect gradually (<see cref="ConnectsPerSecond"/>) so the
/// server sees players arriving rather than one burst, and a summary is logged every few seconds.
/// </summary>
public sealed class BotSwarm(string host, int port, int count, string prefix, double hunterShare)
{
    private const double ReportIntervalMs = 10_000;

    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    /// <summary>Milliseconds since the program started; the bots' local clock.</summary>
    public static double NowMs => Clock.Elapsed.TotalMilliseconds;

    public int ConnectsPerSecond { get; init; } = 50;

    private readonly List<Bot> _bots = new();
    private readonly HashSet<Bot> _reportedDisconnects = new();
    private long _lastBytes;

    public void Run(CancellationToken stop)
    {
        BotLog.Info($"Connecting {count} bots to {host}:{port} ({hunterShare:P0} hunters, {ConnectsPerSecond}/s).");
        var last = NowMs;
        var nextReport = NowMs + ReportIntervalMs;
        var lastReport = NowMs;

        while (!stop.IsCancellationRequested)
        {
            var now = NowMs;
            var elapsed = (float)(now - last);
            last = now;

            var due = Math.Min(count, 1 + (int)(now / 1000.0 * ConnectsPerSecond));
            while (_bots.Count < due) StartBot(now);

            foreach (var bot in _bots) bot.Update(now, elapsed);

            if (now >= nextReport)
            {
                Report(now - lastReport);
                lastReport = now;
                nextReport = now + ReportIntervalMs;
            }
            Thread.Sleep(1);
        }

        foreach (var bot in _bots) bot.Stop();
        BotLog.Info("Bots stopped.");
    }

    private void StartBot(double now)
    {
        var number = _bots.Count + 1;
        var hunter = number % 100 < hunterShare * 100;
        var bot = new Bot($"{prefix}{number:D4}", hunter, seed: HashCode.Combine(prefix, number));
        bot.Connect(host, port, now);
        _bots.Add(bot);
    }

    private void Report(double intervalMs)
    {
        int inGame = 0, dead = 0, kills = 0, disconnected = 0;
        long visible = 0, bytes = 0;
        foreach (var bot in _bots)
        {
            bytes += bot.BytesReceived;
            kills += bot.Kills;
            switch (bot.CurrentState)
            {
                case Bot.State.InGame:
                    inGame++;
                    visible += bot.Visible;
                    if (bot.IsDead) dead++;
                    break;
                case Bot.State.Disconnected:
                    disconnected++;
                    if (_reportedDisconnects.Add(bot))
                        BotLog.Info($"A bot was disconnected: {bot.DisconnectReason}");
                    break;
            }
        }

        var kbPerSecond = (bytes - _lastBytes) / 1024.0 / (intervalMs / 1000.0);
        _lastBytes = bytes;
        BotLog.Info($"{inGame}/{_bots.Count} in game ({dead} dead, {disconnected} disconnected), " +
                    $"see {(inGame == 0 ? 0 : (double)visible / inGame):F0} ships on average, {kills} NPC kills, " +
                    $"receiving {kbPerSecond:F0} KB/s ({(inGame == 0 ? 0 : kbPerSecond / inGame):F1} KB/s per bot).");
    }
}
