using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Loads and saves pilots on a worker thread, so the game loop never waits for the database. Jobs run one at a
/// time in the order queued (a logout's save always lands before the same pilot's next load). Results come back
/// as callbacks that the game thread runs in <see cref="RunCompletions"/>: game state is still touched by one
/// thread only. A save may have a callback too (a player handed to another server waits for its save).
/// <para>
/// Loading also takes the pilot's <see cref="OnlinePilot"/> row, the cluster-wide lock that makes this server the
/// pilot's only writer. If another live server holds it, the load answers <see cref="PilotLoadResult.BusyOn"/>
/// and loads nothing. A logout or handover save gives the row back in the same transaction.
/// </para>
/// </summary>
public sealed class PilotStore : IDisposable
{
    private const int MaxSavesPerBatch = 200;

    private readonly DbContextOptions<SpaceMmoDbContext> _options;
    private readonly string _serverId;
    private readonly BlockingCollection<Job> _jobs = new();
    private readonly ConcurrentQueue<Action> _completions = new();
    private readonly Thread _worker;

    private abstract record Job;
    private sealed record LoadJob(long PilotId, Action<PilotLoadResult> Done) : Job;
    private sealed record SaveJob(PilotSnapshot Snapshot, Action<bool>? Done) : Job;
    private sealed record ReleaseJob(long PilotId) : Job;

    /// <param name="serverId">This process in the map directory: the owner written to <c>online_pilots</c>.</param>
    public PilotStore(string connectionString, string serverId)
    {
        _options = SpaceMmoDbContext.CreateOptions(connectionString);
        _serverId = serverId;
        _worker = new Thread(Work) { Name = "PilotStore", IsBackground = true };
        _worker.Start();
    }

    /// <summary>Jobs waiting for the database (for the stats line).</summary>
    public int Pending => _jobs.Count;

    /// <summary>Takes the pilot's online row and loads it; <paramref name="done"/> runs later on the game thread.</summary>
    public void Load(long pilotId, Action<PilotLoadResult> done) => _jobs.Add(new LoadJob(pilotId, done));

    /// <summary>Saves a pilot; <paramref name="done"/>, if given, runs later on the game thread with the outcome.</summary>
    public void Save(PilotSnapshot snapshot, Action<bool>? done = null) => _jobs.Add(new SaveJob(snapshot, done));

    /// <summary>
    /// Gives back the pilot's online row if this server holds it (a pilot that left while loading, or one another
    /// server wants and this one does not play anymore). Queued behind the saves, so it never comes before them.
    /// </summary>
    public void Release(long pilotId) => _jobs.Add(new ReleaseJob(pilotId));

    /// <summary>Runs the callbacks of finished loads. Call from the game thread.</summary>
    public void RunCompletions()
    {
        while (_completions.TryDequeue(out var completion)) completion();
    }

    /// <summary>Finishes the queued jobs (shutdown), waiting at most <paramref name="timeout"/>.</summary>
    public bool Drain(TimeSpan timeout)
    {
        _jobs.CompleteAdding();
        return _worker.Join(timeout);
    }

    public void Dispose()
    {
        if (!_jobs.IsAddingCompleted) Drain(TimeSpan.FromSeconds(10));
        _jobs.Dispose();
    }

    private void Work()
    {
        var saves = new List<SaveJob>();
        foreach (var job in _jobs.GetConsumingEnumerable())
        {
            switch (job)
            {
                case LoadJob load:
                    RunLoad(load);
                    break;
                case ReleaseJob release:
                    RunRelease(release.PilotId);
                    break;
                case SaveJob save:
                    // Take the saves queued right behind it too: one transaction instead of many.
                    saves.Clear();
                    saves.Add(save);
                    while (saves.Count < MaxSavesPerBatch && _jobs.TryTake(out var next))
                    {
                        if (next is SaveJob more) saves.Add(more);
                        else
                        {
                            RunSaves(saves);
                            saves.Clear();
                            if (next is LoadJob nextLoad) RunLoad(nextLoad);
                            if (next is ReleaseJob nextRelease) RunRelease(nextRelease.PilotId);
                            break;
                        }
                    }
                    if (saves.Count > 0) RunSaves(saves);
                    break;
            }
        }
    }

    private void RunLoad(LoadJob load)
    {
        var result = LoadPilot(load.PilotId);
        _completions.Enqueue(() => load.Done(result));
    }

    private void RunSaves(List<SaveJob> saves)
    {
        var ok = SaveBatch(saves);
        foreach (var save in saves)
            if (save.Done is { } done) _completions.Enqueue(() => done(ok));
    }

    private void RunRelease(long pilotId)
    {
        try
        {
            using var db = new SpaceMmoDbContext(_options);
            db.OnlinePilots.Where(o => o.PilotId == pilotId && o.ServerId == _serverId).ExecuteDelete();
        }
        catch (Exception e)
        {
            Log.Warn($"Releasing pilot {pilotId} failed: {e.GetBaseException().Message}");
        }
    }

    private PilotLoadResult LoadPilot(long pilotId)
    {
        try
        {
            using var db = new SpaceMmoDbContext(_options);
            var pilot = db.Pilots.AsNoTracking().FirstOrDefault(p => p.Id == pilotId);
            if (pilot is null) return PilotLoadResult.NotFound;

            // Take the online row unless another live server holds it (a stale one is taken over).
            var staleSeconds = MapServer.LiveWindow.TotalSeconds;
            var holder = db.Database.SqlQuery<string>($"""
                INSERT INTO online_pilots (pilot_id, server_id, map_id, heartbeat_at)
                VALUES ({pilotId}, {_serverId}, {pilot.MapId}, now())
                ON CONFLICT (pilot_id) DO UPDATE
                    SET server_id = excluded.server_id, map_id = excluded.map_id, heartbeat_at = excluded.heartbeat_at
                    WHERE online_pilots.server_id = excluded.server_id
                       OR online_pilots.heartbeat_at < now() - make_interval(secs => {staleSeconds})
                RETURNING server_id AS "Value"
                """).ToList();
            if (holder.Count == 0)
            {
                var busyOn = db.OnlinePilots.AsNoTracking().Where(o => o.PilotId == pilotId)
                    .Select(o => o.ServerId).FirstOrDefault();
                return new PilotLoadResult(null, false, busyOn ?? "");
            }

            var position = pilot is { PositionX: { } x, PositionY: { } y } ? new System.Numerics.Vector2(x, y) : (System.Numerics.Vector2?)null;
            var hangar = HangarJson.Read(pilot.Hangar, pilot.Credits);
            return new PilotLoadResult(
                new PilotRecord(pilot.Id, pilot.Name, pilot.Faction, pilot.Xp, pilot.MapId, position, hangar), false);
        }
        catch (Exception e)
        {
            Log.Error($"Loading pilot {pilotId} failed: {e.Message}");
            return PilotLoadResult.Error;
        }
    }

    private bool SaveBatch(List<SaveJob> saves)
    {
        try
        {
            using var db = new SpaceMmoDbContext(_options);
            using var transaction = db.Database.BeginTransaction();
            var now = DateTimeOffset.UtcNow;
            foreach (var s in saves.Select(save => save.Snapshot))
            {
                db.Pilots.Where(p => p.Id == s.PilotId).ExecuteUpdate(set => set
                    .SetProperty(p => p.Xp, s.Xp)
                    .SetProperty(p => p.Credits, s.Credits)
                    .SetProperty(p => p.MapId, s.MapId)
                    .SetProperty(p => p.PositionX, s.Position.X)
                    .SetProperty(p => p.PositionY, s.Position.Y)
                    .SetProperty(p => p.Hangar, s.Hangar)
                    .SetProperty(p => p.UpdatedAt, now));
                var online = db.OnlinePilots.Where(o => o.PilotId == s.PilotId && o.ServerId == _serverId);
                if (s.Release) online.ExecuteDelete();
                else online.ExecuteUpdate(set => set.SetProperty(o => o.MapId, s.MapId));
                foreach (var entry in s.Ledger)
                    db.PilotTransactions.Add(new PilotTransaction
                    {
                        PilotId = s.PilotId,
                        Kind = entry.Kind,
                        Credits = entry.Change.Credits,
                        Eter = entry.Change.Eter,
                        Energy = entry.Change.Energy,
                        Reference = entry.Reference,
                        CreatedAt = now,
                    });
            }
            db.SaveChanges();
            transaction.Commit();
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"Saving {saves.Count} pilot(s) failed: {e.Message}");
            return false;
        }
    }
}
