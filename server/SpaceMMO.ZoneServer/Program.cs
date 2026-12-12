using SpaceMMO.Shared.Net;
using SpaceMMO.ZoneServer;

// Usage: SpaceMMO.ZoneServer [--port 7777] [--max-players 2000] [--log-file path] [--stop-file path] [--dev]
// --dev: development server (free test credits for players who ask; the editor panel starts it like this).
// Ctrl+C, or creating the stop file, shuts the server down cleanly: every online pilot is saved first. The stop
// file is for launchers that run the server without a console (the editor panel).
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

using var stopFileWatch = ReadArg(args, "--stop-file") is { } stopFile ? WatchStopFile(stopFile, stop) : null;

new ZoneServer(port, maxPlayers, devMode: args.Contains("--dev")).Run(stop.Token);

static Timer WatchStopFile(string path, CancellationTokenSource stop)
{
    path = Path.GetFullPath(path);
    File.Delete(path); // left over from an earlier run
    return new Timer(_ =>
    {
        if (!File.Exists(path)) return;
        File.Delete(path);
        Log.Info("Stop file found, shutting down.");
        stop.Cancel();
    }, null, 500, 500);
}

static string? ReadArg(string[] args, string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static int ReadIntArg(string[] args, string name, int fallback) =>
    int.TryParse(ReadArg(args, name), out var value) ? value : fallback;
