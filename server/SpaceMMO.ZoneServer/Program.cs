using SpaceMMO.Shared.Net;
using SpaceMMO.ZoneServer;

// Usage: SpaceMMO.ZoneServer [--port 7777] [--max-players 500]
var port = ReadIntArg(args, "--port", NetConfig.DefaultZonePort);
var maxPlayers = ReadIntArg(args, "--max-players", 500);

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // let the loop finish its tick and shut down cleanly
    stop.Cancel();
};

new ZoneServer(port, maxPlayers).Run(stop.Token);

static int ReadIntArg(string[] args, string name, int fallback)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var value) ? value : fallback;
}
