using System.Diagnostics;
using System.Numerics;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.Validation;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Real-time server for the map it hosts. Everything (network events and simulation) runs on the thread
/// that calls <see cref="Run"/>, so game code needs no locks. Packets are handled as soon as they arrive
/// (the loop wakes about every millisecond); the simulation steps at the fixed tick rate.
/// </summary>
public sealed class ZoneServer
{
    /// <summary>Move commands closer together than this are ignored (a held mouse button sends ~10 per second).</summary>
    private const long MinMoveCommandIntervalMs = 50;

    private readonly int _port;
    private readonly int _maxPlayers;
    private readonly NetManager _net;
    private readonly NetDataWriter _writer = new();
    private readonly Dictionary<int, Session> _sessions = new();
    private readonly Map _map = new();
    private readonly Stopwatch _clock = new();
    private bool _pendingSend;

    public long Tick { get; private set; }

    /// <summary>Server time in milliseconds since start. This is the clock clients synchronize to.</summary>
    private long NowMs => _clock.ElapsedMilliseconds;

    public ZoneServer(int port, int maxPlayers)
    {
        _port = port;
        _maxPlayers = maxPlayers;

        var listener = new EventBasedNetListener();
        listener.ConnectionRequestEvent += OnConnectionRequest;
        listener.PeerConnectedEvent += OnPeerConnected;
        listener.PeerDisconnectedEvent += OnPeerDisconnected;
        listener.NetworkReceiveEvent += OnNetworkReceive;

        _net = new NetManager(listener) { AutoRecycle = true };
    }

    /// <summary>Runs the server loop until <paramref name="stop"/> is cancelled.</summary>
    public void Run(CancellationToken stop)
    {
        if (!_net.Start(_port))
            throw new InvalidOperationException($"Could not open UDP port {_port}.");
        Log.Info($"Zone server listening on UDP {_port}, {NetConfig.TickRate} Hz, max {_maxPlayers} players.");

        using var timerResolution = new TimerResolution();
        var tickLength = TimeSpan.FromSeconds(1.0 / NetConfig.TickRate);
        _clock.Start();
        var nextTick = _clock.Elapsed;

        while (!stop.IsCancellationRequested)
        {
            // Handle packets right away instead of once per tick: a command or time sync would otherwise wait
            // up to a whole tick (50 ms) before the server even reads it.
            _net.PollEvents();

            if (_clock.Elapsed >= nextTick)
            {
                Simulate();
                Tick++;
                nextTick += tickLength;
                if (_clock.Elapsed - nextTick > tickLength * 5)
                {
                    Log.Warn($"Tick {Tick} is {(_clock.Elapsed - nextTick).TotalMilliseconds:F0} ms behind; skipping ahead.");
                    nextTick = _clock.Elapsed;
                }
            }

            // Send what this pass produced now rather than at LiteNetLib's next periodic flush (~15 ms).
            if (_pendingSend)
            {
                _pendingSend = false;
                _net.TriggerUpdate();
            }

            Thread.Sleep(1);
        }

        _net.Stop();
        Log.Info("Zone server stopped.");
    }

    private void Simulate()
    {
        // Movement needs no per-tick work: positions follow from each ship's MoveState.
        // Phase 2: combat and NPCs.
    }

    // ---- Connection events ----

    private void OnConnectionRequest(ConnectionRequest request)
    {
        if (_net.ConnectedPeersCount >= _maxPlayers)
        {
            request.Reject();
            return;
        }
        request.AcceptIfKey(NetConfig.ConnectionKey);
    }

    private void OnPeerConnected(NetPeer peer)
    {
        _sessions[peer.Id] = new Session(peer);
        Log.Info($"Peer {peer.Id} connected from {peer}.");
    }

    private void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
    {
        if (!_sessions.Remove(peer.Id, out var session))
            return;

        if (session.Ship is { } ship)
        {
            _map.Remove(ship.Id);
            SendToObservers(ship, new EntityDespawnPacket(ship.Id));
        }
        Log.Info($"Peer {peer.Id} ({session.PlayerName ?? "not accepted"}) disconnected: {info.Reason}. " +
                 $"Online: {AcceptedCount()}.");
    }

    private void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        if (!_sessions.TryGetValue(peer.Id, out var session))
            return;

        try
        {
            if (!PacketIO.TryReadType(reader, out var type))
            {
                Kick(session, ErrorCode.BadPacket, "Unknown packet.");
                return;
            }

            // Until Hello is accepted, Hello is the only packet a client may send.
            if (!session.IsAccepted && type != PacketType.Hello)
            {
                Kick(session, ErrorCode.BadPacket, "Expected Hello.");
                return;
            }

            switch (type)
            {
                case PacketType.Hello:
                    HandleHello(session, HelloPacket.Read(reader));
                    break;
                case PacketType.TimeSyncRequest:
                    var request = TimeSyncRequestPacket.Read(reader);
                    Send(session, new TimeSyncResponsePacket(request.ClientTimeMs, NowMs), DeliveryMethod.Unreliable);
                    break;
                case PacketType.MoveTo:
                    HandleMoveTo(session, MoveToPacket.Read(reader));
                    break;
                default:
                    Kick(session, ErrorCode.BadPacket, $"Unexpected packet {type}.");
                    break;
            }
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException)
        {
            // Truncated or malformed packet.
            Kick(session, ErrorCode.BadPacket, "Malformed packet.");
        }
    }

    // ---- Commands ----

    private void HandleHello(Session session, HelloPacket hello)
    {
        if (session.IsAccepted)
        {
            Kick(session, ErrorCode.BadPacket, "Hello sent twice.");
            return;
        }
        if (hello.ProtocolVersion != NetConfig.ProtocolVersion)
        {
            Kick(session, ErrorCode.ProtocolMismatch,
                $"Client protocol {hello.ProtocolVersion}, server protocol {NetConfig.ProtocolVersion}. Please update the game.");
            return;
        }

        var name = hello.PlayerName.Trim();
        if (!PlayerName.IsValid(name))
        {
            Kick(session, ErrorCode.InvalidName, "Name must be 3-16 letters, digits, '_' or '-'.");
            return;
        }

        var ship = _map.SpawnPlayerShip(name, NowMs);
        session.PlayerName = name;
        session.Ship = ship;

        // Order matters: the client must know its own entity id before the spawns arrive (all reliable-ordered).
        Send(session, new WelcomePacket(ship.Id, NetConfig.TickRate, NowMs, $"Welcome, {name}!"));
        foreach (var other in _map.Ships)
            Send(session, other.ToSpawnPacket());
        SendToObservers(ship, ship.ToSpawnPacket(), except: session);

        Log.Info($"Peer {session.Peer.Id} accepted as '{name}' (entity {ship.Id}). Online: {AcceptedCount()}.");
    }

    private void HandleMoveTo(Session session, MoveToPacket move)
    {
        if (!float.IsFinite(move.X) || !float.IsFinite(move.Y))
        {
            Kick(session, ErrorCode.BadPacket, "Invalid move target.");
            return;
        }

        var now = NowMs;
        if (now - session.LastMoveCommandMs < MinMoveCommandIntervalMs)
            return; // too frequent: drop silently, the next one will get through
        session.LastMoveCommandMs = now;

        var ship = session.Ship!;
        var state = _map.MoveTo(ship, new Vector2(move.X, move.Y), now);
        SendToObservers(ship, new EntityMovePacket(ship.Id, state));
    }

    // ---- Sending ----

    private void Send<T>(Session session, in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered)
        where T : IPacket
    {
        session.Peer.Send(PacketIO.Write(_writer, packet), method);
        _pendingSend = true;
    }

    /// <summary>
    /// Sends a packet about <paramref name="subject"/> to every client that can see it. For now that is everyone
    /// on the map; Phase 3 narrows it to the area of interest.
    /// </summary>
    private void SendToObservers<T>(ShipEntity subject, in T packet, Session? except = null) where T : IPacket
    {
        PacketIO.Write(_writer, packet);
        foreach (var session in _sessions.Values)
            if (session.IsAccepted && session != except)
                session.Peer.Send(_writer, DeliveryMethod.ReliableOrdered);
        _pendingSend = true;
    }

    private int AcceptedCount() => _sessions.Values.Count(s => s.IsAccepted);

    /// <summary>
    /// Disconnects the client. The <see cref="ErrorPacket"/> rides inside the disconnect packet itself
    /// (the client reads it from <c>DisconnectInfo.AdditionalData</c>), because packets still queued
    /// when a peer is disconnected are dropped.
    /// </summary>
    private void Kick(Session session, ErrorCode code, string message)
    {
        Log.Warn($"Kicking peer {session.Peer.Id}: {code} ({message})");
        _net.DisconnectPeer(session.Peer, PacketIO.Write(_writer, new ErrorPacket(code, message)));
    }
}
