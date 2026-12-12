using System.Net.Http.Json;
using SpaceMMO.Shared.Account;

namespace SpaceMMO.Bots;

/// <summary>
/// Fetches game tickets for the bots from the account API's development endpoint, a chunk at a time and in the
/// background. Tickets expire a minute after they are issued, so they are fetched shortly before they are used.
/// </summary>
public sealed class TicketSource(string apiUrl, string prefix, int total, int chunkSize)
{
    private const double RetryDelayMs = 2000;

    private readonly HttpClient _http = new() { BaseAddress = new Uri(apiUrl), Timeout = TimeSpan.FromSeconds(30) };
    private readonly Queue<string> _tickets = new();
    private Task<BotTicketsResponse?>? _fetch;
    private int _requested;
    private int _fetchFirst;
    private double _retryAtMs;

    /// <summary>The zone server named by the last answer; null until one arrived.</summary>
    public (string Host, int Port)? Zone { get; private set; }

    /// <summary>Collects a finished fetch and starts the next one when the queue runs low. Call every loop.</summary>
    public void Update(double nowMs)
    {
        if (_fetch is { IsCompleted: true })
        {
            if (_fetch.IsCompletedSuccessfully && _fetch.Result is { } response)
            {
                foreach (var ticket in response.Tickets) _tickets.Enqueue(ticket);
                Zone ??= (response.ZoneHost, response.ZonePort);
            }
            else
            {
                BotLog.Info($"Could not get tickets from {apiUrl}: " +
                            $"{_fetch.Exception?.GetBaseException().Message ?? "no answer"}. Retrying.");
                _requested = _fetchFirst - 1; // ask for the same bots again
                _retryAtMs = nowMs + RetryDelayMs;
            }
            _fetch = null;
        }

        if (_fetch is null && _requested < total && _tickets.Count < chunkSize / 2 && nowMs >= _retryAtMs)
        {
            _fetchFirst = _requested + 1;
            var count = Math.Min(chunkSize, total - _requested);
            _requested += count;
            _fetch = Fetch(new BotTicketsRequest(prefix, _fetchFirst, count));
        }
    }

    public bool TryTake(out string ticket) => _tickets.TryDequeue(out ticket!);

    private async Task<BotTicketsResponse?> Fetch(BotTicketsRequest request)
    {
        using var response = await _http.PostAsJsonAsync("/dev/bot-tickets", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<BotTicketsResponse>();
    }
}
