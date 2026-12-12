using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Runs social database work (<see cref="SocialService"/>) on a worker thread, one job at a time in the order
/// queued, so the game loop never waits for the database. Like <see cref="PilotStore"/>, each result comes back as
/// a callback that the game thread runs in <see cref="RunCompletions"/>.
/// </summary>
public sealed class SocialStore : IDisposable
{
    private readonly DbContextOptions<SpaceMmoDbContext> _options;
    private readonly BlockingCollection<Action<SpaceMmoDbContext>> _jobs = new();
    private readonly ConcurrentQueue<Action> _completions = new();
    private readonly Thread _worker;

    public SocialStore(string connectionString)
    {
        _options = SpaceMmoDbContext.CreateOptions(connectionString);
        _worker = new Thread(Work) { Name = "SocialStore", IsBackground = true };
        _worker.Start();
    }

    public int Pending => _jobs.Count;

    /// <summary>
    /// Runs <paramref name="work"/> against the database; <paramref name="done"/> runs later on the game thread
    /// with its result, or with <paramref name="failed"/> if it threw.
    /// </summary>
    public void Run<T>(Func<SocialService, T> work, Action<T> done, T failed)
    {
        if (_jobs.IsAddingCompleted) return; // shutting down
        _jobs.Add(db =>
        {
            T result;
            try
            {
                result = work(new SocialService(db));
            }
            catch (Exception e)
            {
                Log.Error($"Social job failed: {e.GetBaseException().Message}");
                result = failed;
            }
            _completions.Enqueue(() => done(result));
        });
    }

    /// <summary>Runs <paramref name="work"/> with no result to wait for (errors are logged).</summary>
    public void Run(Action<SocialService> work) => Run(service => { work(service); return true; }, _ => { }, false);

    /// <summary>Runs the callbacks of finished jobs. Call from the game thread.</summary>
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
        foreach (var job in _jobs.GetConsumingEnumerable())
        {
            using var db = new SpaceMmoDbContext(_options);
            job(db);
        }
    }
}
