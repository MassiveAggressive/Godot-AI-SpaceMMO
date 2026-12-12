using System.Collections.Concurrent;
using System.Text.Json;
using Npgsql;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Messages between the zone servers of the cluster, over PostgreSQL LISTEN/NOTIFY: whatever one server publishes
/// reaches every server listening, itself included, within milliseconds. Used for chat across servers, social
/// changes, invitations and logging a pilot out elsewhere.
/// <para>
/// Two background threads: one sends what <see cref="Publish"/> queued, one listens on its own connection
/// (reconnecting if the database goes away; messages sent meanwhile are lost, which chat can afford). The game
/// thread takes what arrived with <see cref="Receive"/>. If messaging ever needs more than this, only this class
/// changes (for example to Redis).
/// </para>
/// </summary>
public sealed class ClusterBus : IDisposable
{
    private const string Channel = "spacemmo_bus";

    /// <summary>PostgreSQL's limit for a notification payload is 8000 bytes.</summary>
    private const int MaxPayloadBytes = 7900;

    private readonly string _connectionString;
    private readonly BlockingCollection<string> _outbox = new();
    private readonly ConcurrentQueue<BusMessage> _inbox = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _sender;
    private readonly Thread _listener;

    public ClusterBus(string connectionString)
    {
        _connectionString = connectionString;
        _sender = new Thread(Send) { Name = "ClusterBus.Send", IsBackground = true };
        _listener = new Thread(Listen) { Name = "ClusterBus.Listen", IsBackground = true };
        _sender.Start();
        _listener.Start();
    }

    /// <summary>Messages published (by any server) since the counters were last read, for the stats line.</summary>
    public int Received;
    public int Sent;

    /// <summary>Queues a message for every server. Never blocks.</summary>
    public void Publish(BusMessage message)
    {
        var json = JsonSerializer.Serialize(message);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxPayloadBytes)
        {
            Log.Warn($"Bus message too large, dropped: {message.Kind}.");
            return;
        }
        if (!_outbox.IsAddingCompleted) _outbox.Add(json);
    }

    /// <summary>Takes the next message that arrived. Call from the game thread.</summary>
    public bool Receive(out BusMessage message) => _inbox.TryDequeue(out message!);

    public void Dispose()
    {
        _outbox.CompleteAdding();
        _sender.Join(TimeSpan.FromSeconds(3));
        _stop.Cancel();
        _listener.Join(TimeSpan.FromSeconds(3));
        _stop.Dispose();
    }

    private void Send()
    {
        NpgsqlConnection? connection = null;
        foreach (var payload in _outbox.GetConsumingEnumerable())
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (connection is null)
                    {
                        connection = new NpgsqlConnection(_connectionString);
                        connection.Open();
                    }
                    using var command = new NpgsqlCommand("SELECT pg_notify(@channel, @payload)", connection);
                    command.Parameters.AddWithValue("channel", Channel);
                    command.Parameters.AddWithValue("payload", payload);
                    command.ExecuteNonQuery();
                    Interlocked.Increment(ref Sent);
                    break;
                }
                catch (Exception e)
                {
                    connection?.Dispose();
                    connection = null;
                    if (attempt == 1) Log.Warn($"Bus message not sent: {e.GetBaseException().Message}");
                }
            }
        }
        connection?.Dispose();
    }

    private void Listen()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var connection = new NpgsqlConnection(_connectionString);
                connection.Open();
                connection.Notification += (_, e) =>
                {
                    try
                    {
                        if (JsonSerializer.Deserialize<BusMessage>(e.Payload) is { } message)
                        {
                            _inbox.Enqueue(message);
                            Interlocked.Increment(ref Received);
                        }
                    }
                    catch (JsonException)
                    {
                        Log.Warn("Unreadable bus message ignored.");
                    }
                };
                using (var listen = new NpgsqlCommand($"LISTEN {Channel}", connection)) listen.ExecuteNonQuery();
                while (!_stop.IsCancellationRequested) connection.Wait(500);
            }
            catch (Exception e) when (!_stop.IsCancellationRequested)
            {
                Log.Warn($"Bus listener lost the database ({e.GetBaseException().Message}); reconnecting...");
                _stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(2));
            }
            catch
            {
                // shutting down
            }
        }
    }
}
