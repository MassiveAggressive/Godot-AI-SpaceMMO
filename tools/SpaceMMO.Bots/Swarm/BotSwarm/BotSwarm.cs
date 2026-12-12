using System.Diagnostics;
using SpaceMMO.Shared.Account;

namespace SpaceMMO.Bots;

/// <summary>
/// Runs many <see cref="Bot"/>s from one thread. Bots connect gradually (<see cref="ConnectsPerSecond"/>) so the
/// server sees players arriving rather than one burst, and a summary is logged every few seconds. Each bot logs in
/// with a game ticket from <see cref="TicketSource"/> on the zone server hosting its map; <paramref name="server"/>,
/// when given, overrides the zone server the account API names.
/// </summary>
public sealed class BotSwarm(string apiUrl, (string Host, int Port)? server, int count, string prefix, double hunterShare)
{
    private const double ReportIntervalMs = 10_000;

    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    /// <summary>Milliseconds since the program started; the bots' local clock.</summary>
    public static double NowMs => Clock.Elapsed.TotalMilliseconds;

    public int ConnectsPerSecond { get; init; } = 50;

    private readonly List<Bot> _bots = new();
    private TicketSource _tickets = null!;
    private readonly HashSet<Bot> _reportedDisconnects = new();
    private long _lastBytes;

    public void Run(CancellationToken stop)
    {
        BotLog.Info($"Connecting {count} bots with tickets from {apiUrl} ({hunterShare:P0} hunters, " +
                    $"{ConnectsPerSecond}/s).");
        _tickets = new TicketSource(apiUrl, prefix, count, chunkSize: Math.Clamp(ConnectsPerSecond * 2, 20, 500));
        var last = NowMs;
        var nextReport = NowMs + ReportIntervalMs;
        var lastReport = NowMs;

        while (!stop.IsCancellationRequested)
        {
            var now = NowMs;
            var elapsed = (float)(now - last);
            last = now;

            _tickets.Update(now);
            var due = Math.Min(count, 1 + (int)(now / 1000.0 * ConnectsPerSecond));
            while (_bots.Count < due && _tickets.TryTake(out var ticket)) StartBot(ticket, now);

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

    private void StartBot(BotTicket ticket, double now)
    {
        var number = _bots.Count + 1;
        var hunter = number % 100 < hunterShare * 100;
        var (host, port) = server ?? (ticket.ZoneHost, ticket.ZonePort);
        if (host.Length == 0)
        {
            BotLog.Info("A bot was skipped: no running zone server hosts its map.");
            return;
        }
        var bot = new Bot(ticket.Ticket, hunter, seed: HashCode.Combine(prefix, number));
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
