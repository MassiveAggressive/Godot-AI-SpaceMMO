using SpaceMMO.Shared.Net;
using SpaceMMO.ZoneServer;

// Usage: SpaceMMO.ZoneServer [--port 7777] [--max-players 2000] [--log-file path]
var port = ReadIntArg(args, "--port", NetConfig.DefaultZonePort);
var maxPlayers = ReadIntArg(args, "--max-players", 2000);
if (ReadArg(args, "--log-file") is { } logFile)
    Log.OpenFile(logFile);

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // let the loop finish its tick and shut down cleanly
    stop.Cancel();
};

new ZoneServer(port, maxPlayers).Run(stop.Token);

static string? ReadArg(string[] args, string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static int ReadIntArg(string[] args, string name, int fallback) =>
    int.TryParse(ReadArg(args, name), out var value) ? value : fallback;
