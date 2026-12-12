using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Loads and saves pilots on a worker thread, so the game loop never waits for the database. Jobs run one at a
/// time in the order queued (a logout's save always lands before the same pilot's next load). Results come back
/// as callbacks that the game thread runs in <see cref="RunCompletions"/>: game state is still touched by one
/// thread only. A save may have a callback too (a player handed to another server waits for its save).
/// </summary>
public sealed class PilotStore : IDisposable
{
    private const int MaxSavesPerBatch = 200;

    private readonly DbContextOptions<SpaceMmoDbContext> _options;
    private readonly BlockingCollection<Job> _jobs = new();
    private readonly ConcurrentQueue<Action> _completions = new();
    private readonly Thread _worker;

    private abstract record Job;
    private sealed record LoadJob(long PilotId, Action<PilotLoadResult> Done) : Job;
    private sealed record SaveJob(PilotSnapshot Snapshot, Action<bool>? Done) : Job;

    public PilotStore(string connectionString)
    {
        _options = SpaceMmoDbContext.CreateOptions(connectionString);
        _worker = new Thread(Work) { Name = "PilotStore", IsBackground = true };
        _worker.Start();
    }

    /// <summary>Jobs waiting for the database (for the stats line).</summary>
    public int Pending => _jobs.Count;

    /// <summary>Loads a pilot; <paramref name="done"/> runs later on the game thread.</summary>
    public void Load(long pilotId, Action<PilotLoadResult> done) => _jobs.Add(new LoadJob(pilotId, done));

    /// <summary>Saves a pilot; <paramref name="done"/>, if given, runs later on the game thread with the outcome.</summary>
    public void Save(PilotSnapshot snapshot, Action<bool>? done = null) => _jobs.Add(new SaveJob(snapshot, done));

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

    private PilotLoadResult LoadPilot(long pilotId)
    {
        try
        {
            using var db = new SpaceMmoDbContext(_options);
            var pilot = db.Pilots.AsNoTracking().FirstOrDefault(p => p.Id == pilotId);
            if (pilot is null) return PilotLoadResult.NotFound;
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
                foreach (var entry in s.Ledger)
                    db.CreditTransactions.Add(new CreditTransaction
                    {
                        PilotId = s.PilotId,
                        Kind = entry.Kind,
                        Credits = entry.Credits,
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
