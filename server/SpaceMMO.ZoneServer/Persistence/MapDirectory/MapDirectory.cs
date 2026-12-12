using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// This server's side of the map directory (<see cref="MapServer"/> rows in the database). <see cref="Claim"/>
/// registers the maps it hosts when it starts; a background thread then refreshes their heartbeat every
/// <see cref="MapServer.HeartbeatInterval"/> and reads which server hosts every other map, for handing players over
/// (<see cref="Find"/>). <see cref="Release"/> removes the rows when the server shuts down cleanly.
/// The heartbeat also keeps this server's <see cref="OnlinePilot"/> rows alive.
/// </summary>
public sealed class MapDirectory : IDisposable
{
    private readonly DbContextOptions<SpaceMmoDbContext> _options;
    private readonly string _host;
    private readonly int _port;
    private readonly IReadOnlyList<int> _maps;
    private readonly CancellationTokenSource _stop = new();
    private Thread? _thread;
    private volatile IReadOnlyDictionary<int, (string Host, int Port)> _live = new Dictionary<int, (string, int)>();

    public MapDirectory(string connectionString, string host, int port, IReadOnlyList<int> maps)
    {
        _options = SpaceMmoDbContext.CreateOptions(connectionString);
        _host = host;
        _port = port;
        _maps = maps;
    }

    /// <summary>Unique to this process: rows with it are ours.</summary>
    public string ServerId { get; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Registers this server's maps and starts the heartbeat. Returns why it could not (a map is hosted by another
    /// live server), or null on success. Throws if the database cannot be reached (or is not migrated yet).
    /// <para>
    /// A row of another server is taken over if its heartbeat is stale, or if it names this server's own address:
    /// this process could open the port, so whatever registered it there is gone (a crash, then a restart).
    /// </para>
    /// </summary>
    public string? Claim()
    {
        if (Write(claiming: true) is { } conflict) return conflict;
        Refresh();
        _thread = new Thread(Beat) { Name = "MapDirectory", IsBackground = true };
        _thread.Start();
        return null;
    }

    /// <summary>The live server hosting <paramref name="mapId"/>, as of the last refresh (a few seconds old at most).</summary>
    public (string Host, int Port)? Find(int mapId) => _live.TryGetValue(mapId, out var zone) ? zone : null;

    /// <summary>Stops the heartbeat and removes this server's rows, so tickets stop pointing here at once.</summary>
    public void Release()
    {
        _stop.Cancel();
        _thread?.Join(TimeSpan.FromSeconds(5));
        try
        {
            using var db = new SpaceMmoDbContext(_options);
            db.MapServers.Where(s => s.ServerId == ServerId).ExecuteDelete();
        }
        catch (Exception e)
        {
            Log.Warn($"Could not remove this server from the map directory: {e.GetBaseException().Message}");
        }
    }

    public void Dispose() => _stop.Dispose();

    private void Beat()
    {
        while (!_stop.Token.WaitHandle.WaitOne(MapServer.HeartbeatInterval))
        {
            try
            {
                Write(claiming: false);
                Refresh();
            }
            catch (Exception e)
            {
                Log.Warn($"Map directory heartbeat failed: {e.GetBaseException().Message}");
            }
        }
    }

    /// <summary>
    /// Writes our rows with a fresh heartbeat. When claiming, a map held by another live server is a conflict and
    /// nothing is written; on a heartbeat such a map is only reported (someone took it over while we hung).
    /// </summary>
    private string? Write(bool claiming)
    {
        using var db = new SpaceMmoDbContext(_options);
        using var transaction = db.Database.BeginTransaction();
        var now = DateTimeOffset.UtcNow;
        var rows = db.MapServers.Where(s => _maps.Contains(s.MapId)).ToDictionary(s => s.MapId);

        foreach (var mapId in _maps)
        {
            if (!rows.TryGetValue(mapId, out var row))
            {
                db.MapServers.Add(new MapServer
                {
                    MapId = mapId, Host = _host, Port = _port, ServerId = ServerId, StartedAt = now, HeartbeatAt = now,
                });
                continue;
            }

            var ours = row.ServerId == ServerId || (row.Host == _host && row.Port == _port) || !row.IsLive(now);
            if (!ours)
            {
                var message = $"Map {mapId} is hosted by another live server at {row.Host}:{row.Port}.";
                if (claiming) return message;
                Log.Warn(message);
                continue;
            }
            if (row.ServerId != ServerId)
            {
                row.ServerId = ServerId;
                row.Host = _host;
                row.Port = _port;
                row.StartedAt = now;
            }
            row.HeartbeatAt = now;
        }

        db.SaveChanges();
        // The pilots playing here stay ours too (online_pilots, the one-writer lock).
        db.OnlinePilots.Where(o => o.ServerId == ServerId).ExecuteUpdate(set => set.SetProperty(o => o.HeartbeatAt, now));
        transaction.Commit();
        return null;
    }

    private void Refresh()
    {
        using var db = new SpaceMmoDbContext(_options);
        var oldest = DateTimeOffset.UtcNow - MapServer.LiveWindow;
        _live = db.MapServers.AsNoTracking()
            .Where(s => s.HeartbeatAt > oldest)
            .ToDictionary(s => s.MapId, s => (s.Host, s.Port));
    }
}
