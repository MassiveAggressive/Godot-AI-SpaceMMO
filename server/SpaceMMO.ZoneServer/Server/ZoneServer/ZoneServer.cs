using System.Diagnostics;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.Validation;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Real-time server for the maps it hosts. Everything (network events and simulation) runs on the thread
/// that calls <see cref="Run"/>, once per tick, so game code needs no locks.
/// </summary>
public sealed class ZoneServer
{
    private readonly int _port;
    private readonly int _maxPlayers;
    private readonly NetManager _net;
    private readonly NetDataWriter _writer = new();
    private readonly Dictionary<int, Session> _sessions = new();

    public long Tick { get; private set; }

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

    /// <summary>Runs the fixed-rate tick loop until <paramref name="stop"/> is cancelled.</summary>
    public void Run(CancellationToken stop)
    {
        if (!_net.Start(_port))
            throw new InvalidOperationException($"Could not open UDP port {_port}.");
        Log.Info($"Zone server listening on UDP {_port}, {NetConfig.TickRate} Hz, max {_maxPlayers} players.");

        var tickLength = TimeSpan.FromSeconds(1.0 / NetConfig.TickRate);
        var clock = Stopwatch.StartNew();
        var nextTick = clock.Elapsed;

        while (!stop.IsCancellationRequested)
        {
            _net.PollEvents();
            Simulate();
            Tick++;

            nextTick += tickLength;
            var wait = nextTick - clock.Elapsed;
            if (wait > TimeSpan.Zero)
                Thread.Sleep(wait);
            else if (wait < -tickLength * 5)
            {
                Log.Warn($"Tick {Tick} is {-wait.TotalMilliseconds:F0} ms behind; skipping ahead.");
                nextTick = clock.Elapsed;
            }
        }

        _net.Stop();
        Log.Info("Zone server stopped.");
    }

    private void Simulate()
    {
        // Phase 1: movement. Phase 2: combat and NPCs.
    }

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
        _sessions.Remove(peer.Id, out var session);
        Log.Info($"Peer {peer.Id} ({session?.PlayerName ?? "not accepted"}) disconnected: {info.Reason}.");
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

        session.PlayerName = name;
        Send(session, new WelcomePacket(session.PlayerId, NetConfig.TickRate, $"Welcome, {name}!"));
        Log.Info($"Peer {session.PlayerId} accepted as '{name}'. Online: {_sessions.Count}.");
    }

    private void Send<T>(Session session, in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered)
        where T : IPacket =>
        session.Peer.Send(PacketIO.Write(_writer, packet), method);

    /// <summary>
    /// Disconnects the client. The <see cref="ErrorPacket"/> rides inside the disconnect packet itself
    /// (the client reads it from <c>DisconnectInfo.AdditionalData</c>), because packets still queued
    /// when a peer is disconnected are dropped.
    /// </summary>
    private void Kick(Session session, ErrorCode code, string message)
    {
        Log.Warn($"Kicking peer {session.PlayerId}: {code} ({message})");
        _net.DisconnectPeer(session.Peer, PacketIO.Write(_writer, new ErrorPacket(code, message)));
    }
}
