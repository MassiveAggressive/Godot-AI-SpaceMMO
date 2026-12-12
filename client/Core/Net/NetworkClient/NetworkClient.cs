using System;
using Godot;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Client.Dev;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Net;

/// <summary>
/// Autoload that owns the connection to the zone server and the estimate of the server clock. Network events are
/// raised from <see cref="_Process"/> (inside <c>PollEvents</c>), so handlers run on the main thread.
/// <para>Command line (after <c>--</c>): <c>--server=host:port</c>, <c>--name=PlayerName</c>, <c>--verbose-net</c>.</para>
/// </summary>
[GlobalClass]
public partial class NetworkClient : Node
{
    public enum State { Disconnected, Connecting, Connected, InGame }

    /// <summary>Time syncs right after joining come quickly to settle the clock, then slow down.</summary>
    private const int FastTimeSyncCount = 5;
    private const double FastTimeSyncIntervalMs = 200;
    private const double TimeSyncIntervalMs = 2000;

    /// <summary>
    /// After a lost or failed connection the client tries again this often, so a server that is still starting
    /// or was restarted is picked up without restarting the game. A kick is final.
    /// </summary>
    private const double ReconnectDelayMs = 1500;

    [Signal] public delegate void StatusChangedEventHandler(string status);
    [Signal] public delegate void WelcomedEventHandler(int playerEntityId, string message);

    // Packet events carry structs, which Godot signals cannot.
    public event Action<EntitySpawnPacket>? EntitySpawned;
    public event Action<EntityMovePacket>? EntityMoved;
    public event Action<int>? EntityDespawned;
    public event Action<ShotPacket>? ShotFired;
    public event Action<HealthPacket>? HealthChanged;
    public event Action<DeathPacket>? EntityDied;
    public event Action<RewardPacket>? Rewarded;
    public event Action<CombatStatePacket>? CombatStateChanged;
    public event Action? ConnectionLost;

    public static NetworkClient Instance { get; private set; } = null!;

    /// <summary>Local monotonic clock in milliseconds.</summary>
    public static double LocalNowMs => Time.GetTicksUsec() / 1000.0;

    public State CurrentState { get; private set; } = State.Disconnected;
    public string Status { get; private set; } = "";
    public int PlayerEntityId { get; private set; } = -1;
    public bool Verbose { get; } = CommandLine.Has("verbose-net");

    /// <summary>Estimated current server time in milliseconds (the clock all <c>MoveState</c>s use).</summary>
    public double ServerNowMs => _clock.ServerTimeMs(LocalNowMs);

    /// <summary>
    /// Round trip of a time sync, in milliseconds: network plus the time both programs take to get to the packet
    /// (the client reads packets once per frame). This is the delay that matters for prediction.
    /// </summary>
    public double RttMs => _clock.RttMs;

    /// <summary>Network round trip only, as measured by LiteNetLib (what games usually show as ping).</summary>
    public int PingMs => _server?.RoundTripTime ?? 0;

    private NetManager _net = null!;
    private NetPeer? _server;
    private readonly NetDataWriter _writer = new();
    private ClockSync _clock = new();
    private string _playerName = "";
    private int _timeSyncsSent;
    private double _nextTimeSyncMs;
    private string _host = "";
    private int _port;
    private double _reconnectAtMs = -1;

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        var listener = new EventBasedNetListener();
        listener.PeerConnectedEvent += OnConnected;
        listener.PeerDisconnectedEvent += OnDisconnected;
        listener.NetworkReceiveEvent += OnReceive;
        _net = new NetManager(listener) { AutoRecycle = true };
        _net.Start();

        _playerName = CommandLine.Value("name") ?? $"Pilot{Random.Shared.Next(1000, 10000)}";
        var (host, port) = ParseServer(CommandLine.Value("server"));
        Connect(host, port);
    }

    public override void _Process(double delta)
    {
        _net.PollEvents();

        if (CurrentState == State.Disconnected && _reconnectAtMs >= 0 && LocalNowMs >= _reconnectAtMs)
        {
            _reconnectAtMs = -1;
            Connect(_host, _port);
        }

        if (CurrentState == State.InGame && LocalNowMs >= _nextTimeSyncMs)
        {
            Send(new TimeSyncRequestPacket(LocalNowMs), DeliveryMethod.Unreliable);
            _timeSyncsSent++;
            _nextTimeSyncMs = LocalNowMs +
                              (_timeSyncsSent < FastTimeSyncCount ? FastTimeSyncIntervalMs : TimeSyncIntervalMs);
        }
    }

    public override void _ExitTree() => _net.Stop();

    public void Connect(string host, int port)
    {
        _host = host;
        _port = port;
        _reconnectAtMs = -1;
        SetStatus(State.Connecting, $"Connecting to {host}:{port}...");
        _server = _net.Connect(host, port, NetConfig.ConnectionKey);
    }

    public void Send<T>(in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered) where T : IPacket
    {
        if (_server is null) return;
        _server.Send(PacketIO.Write(_writer, packet), method);
        _net.TriggerUpdate(); // leave now, not at LiteNetLib's next periodic flush (~15 ms)
    }

    private void OnConnected(NetPeer peer)
    {
        SetStatus(State.Connected, "Connected, logging in...");
        Send(new HelloPacket(NetConfig.ProtocolVersion, _playerName));
    }

    private void OnDisconnected(NetPeer peer, DisconnectInfo info)
    {
        var wasInGame = CurrentState == State.InGame;
        _server = null;
        PlayerEntityId = -1;

        // A server kick carries an ErrorPacket as the disconnect data.
        var reason = info.Reason.ToString();
        var kicked = false;
        if (info.AdditionalData.AvailableBytes > 0
            && PacketIO.TryReadType(info.AdditionalData, out var type) && type == PacketType.Error)
        {
            var error = ErrorPacket.Read(info.AdditionalData);
            reason = $"{error.Code}: {error.Message}";
            kicked = true;
        }

        if (kicked)
            SetStatus(State.Disconnected, $"Disconnected ({reason})");
        else
        {
            _reconnectAtMs = LocalNowMs + ReconnectDelayMs;
            SetStatus(State.Disconnected, $"Disconnected ({reason}), retrying...");
        }
        if (wasInGame) ConnectionLost?.Invoke();
    }

    private void OnReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        if (!PacketIO.TryReadType(reader, out var type))
        {
            GD.PushWarning("Received an unknown packet from the server.");
            return;
        }

        if (type != PacketType.Batch)
        {
            Dispatch(peer, reader, type);
            return;
        }

        // A batch: whole packets back to back until the end of the message.
        while (reader.AvailableBytes > 0)
        {
            if (!PacketIO.TryReadType(reader, out type) || !Dispatch(peer, reader, type))
            {
                GD.PushWarning($"Bad packet {type} inside a batch; skipping the rest of it.");
                return;
            }
        }
    }

    /// <summary>Handles one packet whose type byte was read. Returns false for a type it does not know.</summary>
    private bool Dispatch(NetPeer peer, NetPacketReader reader, PacketType type)
    {
        switch (type)
        {
            case PacketType.Welcome:
                HandleWelcome(peer, WelcomePacket.Read(reader));
                break;
            case PacketType.TimeSyncResponse:
                var sync = TimeSyncResponsePacket.Read(reader);
                _clock.AddSample(sync.ClientTimeMs, sync.ServerTimeMs, LocalNowMs);
                if (Verbose)
                    GD.Print($"[Net] Time sync: round trip {LocalNowMs - sync.ClientTimeMs:F1} ms " +
                             $"(network only: {peer.RoundTripTime} ms), using {_clock.RttMs:F1} ms");
                break;
            case PacketType.EntitySpawn:
                EntitySpawned?.Invoke(EntitySpawnPacket.Read(reader));
                break;
            case PacketType.EntityMove:
                EntityMoved?.Invoke(EntityMovePacket.Read(reader));
                break;
            case PacketType.EntityDespawn:
                EntityDespawned?.Invoke(EntityDespawnPacket.Read(reader).EntityId);
                break;
            case PacketType.Shot:
                ShotFired?.Invoke(ShotPacket.Read(reader));
                break;
            case PacketType.Health:
                HealthChanged?.Invoke(HealthPacket.Read(reader));
                break;
            case PacketType.Death:
                EntityDied?.Invoke(DeathPacket.Read(reader));
                break;
            case PacketType.Reward:
                Rewarded?.Invoke(RewardPacket.Read(reader));
                break;
            case PacketType.CombatState:
                CombatStateChanged?.Invoke(CombatStatePacket.Read(reader));
                break;
            default:
                GD.PushWarning($"Unhandled packet {type}.");
                return false;
        }
        return true;
    }

    private void HandleWelcome(NetPeer peer, WelcomePacket welcome)
    {
        PlayerEntityId = welcome.PlayerEntityId;
        _clock = new ClockSync();
        _clock.SetInitial(welcome.ServerTimeMs, LocalNowMs, peer.RoundTripTime / 2.0);
        _timeSyncsSent = 0;
        _nextTimeSyncMs = LocalNowMs;

        SetStatus(State.InGame, $"{welcome.Message} (entity {welcome.PlayerEntityId}, {welcome.TickRate} Hz)");
        EmitSignal(SignalName.Welcomed, welcome.PlayerEntityId, welcome.Message);
    }

    private void SetStatus(State state, string status)
    {
        CurrentState = state;
        Status = status;
        GD.Print($"[Net] {status}");
        EmitSignal(SignalName.StatusChanged, status);
    }

    private static (string host, int port) ParseServer(string? value)
    {
        if (string.IsNullOrEmpty(value)) return ("127.0.0.1", NetConfig.DefaultZonePort);
        var colon = value.LastIndexOf(':');
        return colon > 0 && int.TryParse(value[(colon + 1)..], out var port)
            ? (value[..colon], port)
            : (value, NetConfig.DefaultZonePort);
    }
}
