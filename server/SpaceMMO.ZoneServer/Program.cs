using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.World;
using SpaceMMO.ZoneServer;

// Usage: SpaceMMO.ZoneServer [--port 7777] [--maps 101,102,401] [--public-host 127.0.0.1] [--name zone]
//                            [--max-players 2000] [--log-file path] [--stop-file path] [--dev]
//                            [--xp-factor 10] [--job-speed 60]
// --maps: the maps this process hosts (default: all). Each map must be hosted by exactly one running server; they
//   find each other through the map directory in the database.
// --public-host: the address clients reach this server at (written to the map directory with the port).
// --name: shown in the log lines (to tell several servers apart).
// --dev: development server (free test credits and XP for players who ask, the closed lines open; the editor panel
//   starts it like this).
// --xp-factor: with --dev, skill XP is multiplied by this (default 1).
// --job-speed: with --dev, production jobs go this much faster (default 1).
// Ctrl+C, or creating the stop file, shuts the server down cleanly: every online pilot is saved first. The stop
// file is for launchers that run the server without a console (the editor panel).
var port = ReadIntArg(args, "--port", NetConfig.DefaultZonePort);
var maxPlayers = ReadIntArg(args, "--max-players", 2000);
var publicHost = ReadArg(args, "--public-host") ?? "127.0.0.1";
var name = ReadArg(args, "--name");
if (name is not null) Log.Tag = name;
if (ReadArg(args, "--log-file") is { } logFile)
    Log.OpenFile(logFile);

IReadOnlyList<int> maps = MapCatalog.All.Select(m => m.Id).ToList();
if (ReadArg(args, "--maps") is { } mapList)
{
    var ids = mapList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    if (ids.Count == 0 || !ids.All(id => int.TryParse(id, out var mapId) && MapCatalog.Exists(mapId)))
    {
        Log.Error($"--maps must list existing map ids ({string.Join(", ", MapCatalog.All.Select(m => m.Id))}).");
        return 2;
    }
    maps = ids.Select(int.Parse).Distinct().ToList();
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // let the loop finish its tick and shut down cleanly
    stop.Cancel();
};

using var stopFileWatch = ReadArg(args, "--stop-file") is { } stopFile ? WatchStopFile(stopFile, stop) : null;

var options = new ZoneServerOptions(port, maxPlayers, maps, publicHost, name ?? "zone", args.Contains("--dev"),
    args.Contains("--dev") ? Math.Clamp(ReadIntArg(args, "--xp-factor", 1), 1, 1000) : 1,
    args.Contains("--dev") ? Math.Clamp(ReadIntArg(args, "--job-speed", 1), 1, 10_000) : 1);
return new ZoneServer(options).Run(stop.Token) ? 0 : 1;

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
