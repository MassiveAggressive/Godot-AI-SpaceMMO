using System.Globalization;
using SpaceMMO.Bots;
using SpaceMMO.Shared.Net;

// Load test: connects many fake players to a zone server.
// Bots log in with tickets from the account API's development endpoint, which also names the zone server.
// Usage: SpaceMMO.Bots [--api http://localhost:5080] [--server host:port] [--count 100] [--prefix Bot]
//                      [--hunters 0.3] [--connects-per-second 50] [--log-file path]
var api = ReadArg(args, "--api") ?? NetConfig.DefaultAccountApiUrl;
var server = ReadArg(args, "--server") is { } s ? ParseServer(s) : ((string, int)?)null;
var count = int.TryParse(ReadArg(args, "--count"), out var c) ? c : 100;
var prefix = ReadArg(args, "--prefix") ?? "Bot";
var hunters = double.TryParse(ReadArg(args, "--hunters"), NumberStyles.Float, CultureInfo.InvariantCulture, out var h)
    ? Math.Clamp(h, 0, 1)
    : 0.3;
var rate = int.TryParse(ReadArg(args, "--connects-per-second"), out var r) ? Math.Max(1, r) : 50;
if (ReadArg(args, "--log-file") is { } logFile)
    BotLog.OpenFile(logFile);

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

new BotSwarm(api, server, count, prefix, hunters) { ConnectsPerSecond = rate }.Run(stop.Token);

static string? ReadArg(string[] args, string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static (string host, int port) ParseServer(string value)
{
    var colon = value.LastIndexOf(':');
    return colon > 0 && int.TryParse(value[(colon + 1)..], out var p) ? (value[..colon], p) : (value, NetConfig.DefaultZonePort);
}
