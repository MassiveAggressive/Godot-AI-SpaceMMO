using System;
using Godot;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Client.Dev;
using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.Net;

/// <summary>
/// Autoload that owns the connection to the zone server and the estimate of the server clock. Network events are
/// raised from <see cref="_Process"/> (inside <c>PollEvents</c>), so handlers run on the main thread.
/// <para>
/// <see cref="Join"/> gets a game ticket from <see cref="AccountClient"/> and connects to the zone server the API
/// names (the one hosting the pilot's map). A lost connection is retried with a fresh ticket, and so is a map that is
/// offline or on another server; any other kick or a refused ticket ends the game (<see cref="Left"/>).
/// </para>
/// <para>
/// Maps: every <see cref="WelcomePacket"/> puts the player on a map (<see cref="CurrentMap"/>); a second one on the
/// same connection is a jump within the server and raises <see cref="Joined"/> again. A jump to another server comes
/// as a <see cref="TransferPacket"/>: the client drops this connection and joins that server with the ticket inside.
/// To the game this looks like a jump within the server: no <see cref="ConnectionLost"/>, the status stays, the
/// hangar and the windows keep what they show, and nothing but Hello goes out until the new server's Welcome
/// (<see cref="IsTransferring"/>); the times the old server gave (launchers) move onto the new server's clock
/// (<see cref="ClockShiftMs"/>). Only if the new server cannot be reached does it become a lost connection.
/// </para>
/// <para>Command line (after <c>--</c>): <c>--server=host:port</c> overrides the zone server, <c>--verbose-net</c>.</para>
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

    // Packet events carry structs, which Godot signals cannot.
    /// <summary>The player was put on a map (after joining, or after a jump): the old map's view must go.</summary>
    public event Action<WelcomePacket>? Joined;
    public event Action<EntitySpawnPacket>? EntitySpawned;
    public event Action<EntityMovePacket>? EntityMoved;
    public event Action<int>? EntityDespawned;
    public event Action<ShotPacket>? ShotFired;
    public event Action<RocketPacket>? RocketsFired;
    public event Action<RocketHitPacket>? RocketHit;
    public event Action<HealthPacket>? HealthChanged;
    public event Action<DeathPacket>? EntityDied;
    public event Action<RewardPacket>? Rewarded;
    public event Action<CombatStatePacket>? CombatStateChanged;
    public event Action<HangarPacket>? HangarReceived;
    public event Action<AmmoPacket>? AmmoChanged;
    public event Action<ShipChangedPacket>? ShipChanged;
    public event Action<ChatMessagePacket>? ChatReceived;
    public event Action<SpaceMMO.Shared.Social.SocialState>? SocialReceived;
    public event Action<InvitePacket>? Invited;
    public event Action<PilotTagPacket>? PilotTagChanged;
    public event Action<LootPacket>? LootDropped;
    public event Action<LootGonePacket>? LootGone;
    public event Action<MaterialsPacket>? MaterialsChanged;
    /// <summary>The pilot's skills and quests moved on in play.</summary>
    public event Action<ProgressPacket>? ProgressChanged;
    public event Action<SellLockPacket>? SellLockChanged;
    /// <summary>The player's rocket launchers: how many and when they are loaded.</summary>
    public event Action<LauncherPacket>? LaunchersChanged;
    /// <summary>Ore lies on the map, for anyone to mine.</summary>
    public event Action<OrePacket>? OreSpawned;
    public event Action<OreGonePacket>? OreGone;
    /// <summary>A ship starts a mining cycle on an asteroid, or stopped.</summary>
    public event Action<MiningPacket>? Mining;
    /// <summary>The player's own warp began, changed, set off or was called off (<see cref="Warp"/>).</summary>
    public event Action<WarpStatePacket>? WarpChanged;
    /// <summary>A ship in view gets ready to warp, or no longer does.</summary>
    public event Action<WarpSignPacket>? WarpSigned;
    /// <summary>A short message from the server to show the player.</summary>
    public event Action<string>? Noticed;
    /// <summary>The game view must be cleared: the connection dropped (it may come back) or the game ended.</summary>
    public event Action? ConnectionLost;
    /// <summary>The game ended for good (kicked, ticket refused, session over); carries the reason to show.</summary>
    public event Action<string>? Left;

    public static NetworkClient Instance { get; private set; } = null!;

    /// <summary>Local monotonic clock in milliseconds.</summary>
    public static double LocalNowMs => Time.GetTicksUsec() / 1000.0;

    public State CurrentState { get; private set; } = State.Disconnected;
    public string Status { get; private set; } = "";
    public int PlayerEntityId { get; private set; } = -1;
    /// <summary>The pilot as the zone server described it on joining; null outside the game.</summary>
    public WelcomePacket? Welcome { get; private set; }
    /// <summary>The map the player is on; null outside the game.</summary>
    public MapDefinition? CurrentMap { get; private set; }
    /// <summary>
    /// The player's warp. While it is travelling the ship is on no map (the server takes only chat and time syncs)
    /// until the Welcome on the map it goes to, on this server or another.
    /// </summary>
    public WarpStatePacket Warp { get; private set; }
    public bool Verbose { get; } = CommandLine.Has("verbose-net");

    /// <summary>Estimated current server time in milliseconds (the clock all <c>MoveState</c>s use).</summary>
    public double ServerNowMs => _clock.ServerTimeMs(LocalNowMs);

    /// <summary>Moving to another zone server (<see cref="TransferPacket"/>) until its Welcome comes.</summary>
    public bool IsTransferring { get; private set; }

    /// <summary>
    /// How far the clock moved at the last Welcome from another server (new server time minus old server time at the
    /// same moment): server times from the old server plus this are the same moments on the new one. 0 otherwise.
    /// </summary>
    public double ClockShiftMs { get; private set; }

    /// <summary>
    /// Server time to draw this frame at: advances by the frame's (smoothed) delta, so moving ships cover the same
    /// distance in every frame of the same length. <see cref="ServerNowMs"/> reads the wall clock at the moment it
    /// is called, which varies by a few milliseconds from frame to frame (more with a busy frame); ships drawn with it
    /// shook against the camera, which moves by the frame delta. Pulled gently toward <see cref="ServerNowMs"/> so
    /// it never drifts, and set to it after a jump (a new clock estimate after joining, a stall).
    /// </summary>
    public double FrameServerMs { get; private set; }

    private const double FrameClockSnapMs = 100;
    private const double FrameClockCorrectionPerSecond = 2;
    private bool _frameClockSet;

    private void AdvanceFrameClock(double delta)
    {
        var now = ServerNowMs;
        var advanced = FrameServerMs + delta * 1000.0;
        if (!_frameClockSet || System.Math.Abs(now - advanced) > FrameClockSnapMs)
        {
            FrameServerMs = now;
            _frameClockSet = true;
            return;
        }
        FrameServerMs = advanced + (now - advanced) * System.Math.Min(1.0, FrameClockCorrectionPerSecond * delta);
    }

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
    private int _timeSyncsSent;
    private double _nextTimeSyncMs;
    private (string Host, int Port)? _serverOverride;
    private string _ticket = "";
    private double _reconnectAtMs = -1;
    /// <summary>Whether the player wants to be in the game; false after <see cref="Leave"/> or a kick.</summary>
    private bool _playing;
    /// <summary>Bumped by every Join/Leave, so a ticket request that finishes late can tell it is stale.</summary>
    private int _generation;

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        var listener = new EventBasedNetListener();
        listener.PeerConnectedEvent += OnConnected;
        listener.PeerDisconnectedEvent += OnDisconnected;
        listener.NetworkReceiveEvent += OnReceive;
        _net = new NetManager(listener) { AutoRecycle = true };
        _net.Start();

        if (CommandLine.Value("server") is { } server) _serverOverride = ParseServer(server);
        SetStatus(State.Disconnected, "Giriş bekleniyor.");
    }

    public override void _Process(double delta)
    {
        AdvanceFrameClock(delta); // first: the autoload runs before the scene, and packets below use it too
        _net.PollEvents();

        if (_playing && CurrentState == State.Disconnected && _reconnectAtMs >= 0 && LocalNowMs >= _reconnectAtMs)
        {
            _reconnectAtMs = -1;
            Connect();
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

    /// <summary>Enters the game with the logged-in account's pilot.</summary>
    public void Join()
    {
        _playing = true;
        _generation++;
        Connect();
    }

    /// <summary>Leaves the game (logging out). Raises no <see cref="Left"/>: the caller already knows.</summary>
    public void Leave()
    {
        _playing = false;
        _generation++;
        _reconnectAtMs = -1;
        var wasInGame = CurrentState == State.InGame;
        _server?.Disconnect();
        _server = null;
        ResetGame();
        SetStatus(State.Disconnected, "Oyundan çıkıldı.");
        if (wasInGame) ConnectionLost?.Invoke();
    }

    public void Send<T>(in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered) where T : IPacket
    {
        if (_server is null) return;
        if (IsTransferring && packet.Type != PacketType.Hello) return; // the new server takes nothing else before Hello
        _server.Send(PacketIO.Write(_writer, packet), method);
        _net.TriggerUpdate(); // leave now, not at LiteNetLib's next periodic flush (~15 ms)
    }

    /// <summary>Gets a fresh ticket (they are single use and short-lived), then connects with it.</summary>
    private async void Connect()
    {
        var generation = _generation;
        SetStatus(State.Connecting, "Giriş bileti alınıyor...");
        var result = await AccountClient.Instance.GetTicket();
        if (generation != _generation || !_playing) return; // left (or joined again) meanwhile

        if (result.Value is not { } ticket)
        {
            if (result.Error!.Code is AccountClient.Unreachable or ApiErrorCodes.MapOffline)
            {
                _reconnectAtMs = LocalNowMs + ReconnectDelayMs;
                SetStatus(State.Disconnected, $"{result.Error.Message} Yeniden deneniyor...");
            }
            else
                End(result.Error.Message);
            return;
        }

        _ticket = ticket.Ticket;
        var (host, port) = _serverOverride ?? (ticket.ZoneHost, ticket.ZonePort);
        SetStatus(State.Connecting, $"{host}:{port} adresine bağlanılıyor...");
        _server = _net.Connect(host, port, NetConfig.ConnectionKey);
    }

    /// <summary>The game is over for good: no more reconnects.</summary>
    private void End(string reason)
    {
        _playing = false;
        _generation++;
        _reconnectAtMs = -1;
        SetStatus(State.Disconnected, reason);
        Left?.Invoke(reason);
    }

    private void OnConnected(NetPeer peer)
    {
        if (IsTransferring) CurrentState = State.Connected; // the status shown stays: it is only a jump
        else SetStatus(State.Connected, "Bağlandı, pilot yükleniyor...");
        Send(new HelloPacket(NetConfig.ProtocolVersion, _ticket));
    }

    private void OnDisconnected(NetPeer peer, DisconnectInfo info)
    {
        if (peer != _server) return; // an old connection, already given up by Leave
        var wasInGame = CurrentState == State.InGame || IsTransferring;
        IsTransferring = false;
        _server = null;
        ResetGame();

        // A server kick carries an ErrorPacket as the disconnect data.
        if (info.AdditionalData.AvailableBytes > 0
            && PacketIO.TryReadType(info.AdditionalData, out var type) && type == PacketType.Error)
        {
            var error = ErrorPacket.Read(info.AdditionalData);
            GD.Print($"[Net] Kicked: {error.Code}: {error.Message}");
            if (wasInGame) ConnectionLost?.Invoke();
            if (error.Code == ErrorCode.WrongServer)
            {
                // The map is elsewhere: the account API knows where. A --server override would send us back here.
                _reconnectAtMs = LocalNowMs + ReconnectDelayMs;
                SetStatus(State.Disconnected, error.Message +
                                              (_serverOverride is null ? "" : " (--server bunu engelliyor olabilir)"));
                return;
            }
            End(error.Message);
            return;
        }

        _reconnectAtMs = LocalNowMs + ReconnectDelayMs;
        SetStatus(State.Disconnected, $"Bağlantı koptu ({info.Reason}), yeniden deneniyor...");
        if (wasInGame) ConnectionLost?.Invoke();
    }

    private void ResetGame()
    {
        PlayerEntityId = -1;
        Welcome = null;
        CurrentMap = null;
        Warp = default;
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
            case PacketType.Rocket:
                RocketsFired?.Invoke(RocketPacket.Read(reader));
                break;
            case PacketType.RocketHit:
                RocketHit?.Invoke(RocketHitPacket.Read(reader));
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
            case PacketType.Hangar:
                HangarReceived?.Invoke(HangarPacket.Read(reader));
                break;
            case PacketType.Ammo:
                AmmoChanged?.Invoke(AmmoPacket.Read(reader));
                break;
            case PacketType.ShipChanged:
                ShipChanged?.Invoke(ShipChangedPacket.Read(reader));
                break;
            case PacketType.Notice:
                var notice = NoticePacket.Read(reader);
                GD.Print($"[Net] Notice: {notice.Message}");
                Noticed?.Invoke(notice.Message);
                break;
            case PacketType.ChatMessage:
                ChatReceived?.Invoke(ChatMessagePacket.Read(reader));
                break;
            case PacketType.SocialState:
                SocialReceived?.Invoke(SocialStatePacket.Read(reader).State);
                break;
            case PacketType.Invite:
                Invited?.Invoke(InvitePacket.Read(reader));
                break;
            case PacketType.PilotTag:
                PilotTagChanged?.Invoke(PilotTagPacket.Read(reader));
                break;
            case PacketType.Loot:
                LootDropped?.Invoke(LootPacket.Read(reader));
                break;
            case PacketType.LootGone:
                LootGone?.Invoke(LootGonePacket.Read(reader));
                break;
            case PacketType.Materials:
                MaterialsChanged?.Invoke(MaterialsPacket.Read(reader));
                break;
            case PacketType.Progress:
                ProgressChanged?.Invoke(ProgressPacket.Read(reader));
                break;
            case PacketType.SellLock:
                SellLockChanged?.Invoke(SellLockPacket.Read(reader));
                break;
            case PacketType.Launcher:
                LaunchersChanged?.Invoke(LauncherPacket.Read(reader));
                break;
            case PacketType.Ore:
                OreSpawned?.Invoke(OrePacket.Read(reader));
                break;
            case PacketType.OreGone:
                OreGone?.Invoke(OreGonePacket.Read(reader));
                break;
            case PacketType.Mining:
                Mining?.Invoke(MiningPacket.Read(reader));
                break;
            case PacketType.WarpState:
                Warp = WarpStatePacket.Read(reader);
                WarpChanged?.Invoke(Warp);
                break;
            case PacketType.WarpSign:
                WarpSigned?.Invoke(WarpSignPacket.Read(reader));
                break;
            case PacketType.Transfer:
                HandleTransfer(TransferPacket.Read(reader));
                return true; // this connection is gone; nothing after it matters
            default:
                GD.PushWarning($"Unhandled packet {type}.");
                return false;
        }
        return true;
    }

    private void HandleWelcome(NetPeer peer, WelcomePacket welcome)
    {
        var sameServer = CurrentState == State.InGame; // a jump to another map of this server: same clock
        ClockShiftMs = IsTransferring ? welcome.ServerTimeMs + peer.RoundTripTime / 2.0 - ServerNowMs : 0;
        IsTransferring = false;
        PlayerEntityId = welcome.PlayerEntityId;
        Welcome = welcome;
        Warp = default;
        CurrentMap = MapCatalog.Find(welcome.MapId) ?? MapCatalog.Default;
        if (!sameServer)
        {
            _clock = new ClockSync();
            _clock.SetInitial(welcome.ServerTimeMs, LocalNowMs, peer.RoundTripTime / 2.0);
            _timeSyncsSent = 0;
            _nextTimeSyncMs = LocalNowMs;
        }

        SetStatus(State.InGame, $"Oyunda: {welcome.PilotName}, {CurrentMap.Name} ({welcome.TickRate} Hz)");
        Joined?.Invoke(welcome);
    }

    /// <summary>
    /// The pilot now belongs to another zone server (already saved there): drop this connection and join that one
    /// with the ticket this server signed. If that fails, the usual reconnect (through the account API) follows.
    /// </summary>
    private void HandleTransfer(TransferPacket transfer)
    {
        var old = _server;
        _server = null; // OnDisconnected ignores the old connection from here on
        old?.Disconnect();

        // Like a jump within the server: the game keeps what it shows until the new server's Welcome.
        _ticket = transfer.Ticket;
        IsTransferring = true;
        GD.Print($"[Net] Moving to another server ({transfer.Host}:{transfer.Port}).");
        CurrentState = State.Connecting;
        _server = _net.Connect(transfer.Host, transfer.Port, NetConfig.ConnectionKey);
    }

    private void SetStatus(State state, string status)
    {
        CurrentState = state;
        Status = status;
        GD.Print($"[Net] {status}");
        EmitSignal(SignalName.StatusChanged, status);
    }

    private static (string host, int port) ParseServer(string value)
    {
        var colon = value.LastIndexOf(':');
        return colon > 0 && int.TryParse(value[(colon + 1)..], out var port)
            ? (value[..colon], port)
            : (value, NetConfig.DefaultZonePort);
    }
}
