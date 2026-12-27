using System.Diagnostics;
using System.Numerics;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Data;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Real-time server for the maps it hosts (<see cref="ZoneServerOptions.MapIds"/>). Everything (network events and
/// simulation of every map) runs on the thread that calls <see cref="Run"/>, so game code needs no locks. Packets
/// are handled as soon as they arrive (the loop wakes about every millisecond); the maps step at the fixed tick rate.
/// <para>
/// Each map is a <see cref="MapHost"/>: commands go to its <see cref="Map"/>; what changes comes back through
/// <see cref="IMapEvents"/> and is sent to the clients that can see it, as decided by its
/// <see cref="InterestManager"/>.
/// </para>
/// <para>
/// Packets about the world are collected per client and go out once per tick as one <see cref="PacketBatch"/>.
/// Answers to the client's own commands (its own course, combat state, time sync) go out at once; its pending
/// batch is sent first so that order is kept.
/// </para>
/// <para>
/// Players join with a game ticket from the account API (or from another zone server handing them over), checked
/// here by its signature. Pilots are loaded and saved by the <see cref="PilotStore"/> on its own thread; progress is
/// saved every half minute, on logout, on shutdown and at once after purchases and map changes. While a pilot is
/// online this server is the only one writing its progress.
/// </para>
/// <para>
/// Within a star system pilots warp to a tower, portals take them to another system: the map makes the ship ready, then
/// it is there at once. To one of this server's maps the ship moves over and the client gets a new Welcome. A map of another server (found in the <see cref="MapDirectory"/>): the pilot is saved with its new
/// map first, then the client gets a <see cref="TransferPacket"/> with a ticket for that server.
/// </para>
/// <para>
/// A pilot plays on one server at a time: loading it takes its <c>online_pilots</c> row. If another live server
/// holds that row, it is asked over the <see cref="ClusterBus"/> to log the pilot out, and the load is retried until
/// the row is free (at most <see cref="MaxLoadWaitMs"/>). Chat and social commands go to the <see cref="SocialHub"/>.
/// </para>
/// </summary>
public sealed class ZoneServer
{
    /// <summary>Move commands closer together than this are ignored (a held mouse button sends ~10 per second).</summary>
    private const long MinMoveCommandIntervalMs = 50;

    /// <summary>A batch is sent early when it would grow past this, keeping messages within one UDP datagram.</summary>
    private const int MaxBatchBytes = 1100;

    /// <summary>Progress is saved this often (each player on its own schedule) besides logout.</summary>
    private const long SaveIntervalMs = 30_000;

    /// <summary>Hangar actions closer together than this are ignored (each one is saved).</summary>
    private const long MinHangarActionIntervalMs = 100;

    /// <summary>Jump commands closer together than this are ignored.</summary>
    private const long MinJumpIntervalMs = 1000;

    /// <summary>How long a login waits for another server to let its pilot go, and how often it looks.</summary>
    private const long MaxLoadWaitMs = 10_000;
    private const long LoadRetryIntervalMs = 300;

    /// <summary>Most credits one development grant gives.</summary>
    private const int MaxDevGrant = 1_000_000;
    /// <summary>The longest reference the transaction table takes.</summary>
    private const int MaxReferenceLength = 200;

    private readonly ZoneServerOptions _options;
    private readonly NetManager _net;
    private readonly NetDataWriter _writer = new();
    private readonly NetDataWriter _otherWriter = new();
    private readonly Dictionary<int, Session> _sessions = new();          // by peer id
    private readonly Dictionary<int, Session> _sessionsByShip = new();    // by entity id of the player's ship
    private readonly Dictionary<long, Session> _sessionsByPilot = new();  // loading or playing, by pilot id
    private readonly Dictionary<string, long> _usedTickets = new();       // ticket id -> server time it expires
    private readonly Dictionary<int, MapHost> _maps = new();              // by map id
    private readonly HashSet<Session> _deferredMoves = new();             // sessions with a held-back move command
    private readonly EntityIdSource _ids = new();
    private readonly GameTokens _tokens;
    private readonly PilotStore _store;
    private readonly MapDirectory _directory;
    private readonly SocialStore _socialStore;
    private readonly ClusterBus _bus;
    private readonly SocialHub _social;
    private readonly List<Session> _loadRetries = new();
    private long _nextTicketPruneMs;
    private readonly ServerStats _stats = new();
    private readonly Stopwatch _clock = new();
    private readonly Random _random = new();
    private bool _pendingSend;

    public long Tick { get; private set; }

    /// <summary>Server time in milliseconds since start. This is the clock clients synchronize to.</summary>
    internal long NowMs => _clock.ElapsedMilliseconds;
    /// <summary>Wall clock (Unix milliseconds): the same on every server, unlike <see cref="NowMs"/>.</summary>
    internal static long UtcNowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public ZoneServer(ZoneServerOptions options)
    {
        _options = options;
        foreach (var mapId in options.MapIds)
            _maps[mapId] = new MapHost(this, MapCatalog.Get(mapId), _ids);
        _tokens = new GameTokens(ServerConfig.SigningKey());
        var connectionString = ServerConfig.ConnectionString();
        _directory = new MapDirectory(connectionString, options.PublicHost, options.Port, options.MapIds);
        _store = new PilotStore(connectionString, _directory.ServerId);
        _socialStore = new SocialStore(connectionString);
        _bus = new ClusterBus(connectionString);
        _social = new SocialHub(this, _socialStore, _bus);

        var listener = new EventBasedNetListener();
        listener.ConnectionRequestEvent += OnConnectionRequest;
        listener.PeerConnectedEvent += OnPeerConnected;
        listener.PeerDisconnectedEvent += OnPeerDisconnected;
        listener.NetworkReceiveEvent += OnNetworkReceive;

        _net = new NetManager(listener) { AutoRecycle = true, EnableStatistics = true };
    }

    /// <summary>
    /// Runs the server loop until <paramref name="stop"/> is cancelled. Returns false if the server could not take
    /// its maps (another live server hosts one of them, or the database is unreachable).
    /// </summary>
    public bool Run(CancellationToken stop)
    {
        if (!_net.Start(_options.Port))
            throw new InvalidOperationException($"Could not open UDP port {_options.Port}.");
        if (ClaimMaps(stop) is { } problem)
        {
            Log.Error($"{problem} Shutting down.");
            _net.Stop();
            return false;
        }
        Log.Info($"Zone server listening on UDP {_options.Port} as {_options.PublicHost}:{_options.Port}, " +
                 $"{NetConfig.TickRate} Hz, max {_options.MaxPlayers} players" +
                 (_options.DevMode ? ", development mode" : "") +
                 $". Maps: {string.Join(", ", _maps.Values.Select(m => $"{m.Definition.Name} ({m.Definition.Id})"))}.");

        using var timerResolution = new TimerResolution();
        var tickLength = TimeSpan.FromSeconds(1.0 / NetConfig.TickRate);
        _clock.Start();
        var nextTick = _clock.Elapsed;

        while (!stop.IsCancellationRequested)
        {
            // Handle packets right away instead of once per tick: a command or time sync would otherwise wait
            // up to a whole tick (50 ms) before the server even reads it.
            _net.PollEvents();
            _store.RunCompletions(); // pilots loaded (or handed over) meanwhile go on now
            _socialStore.RunCompletions();
            _social.Pump();

            if (_clock.Elapsed >= nextTick)
            {
                var t0 = _clock.Elapsed;
                var now = NowMs;
                ApplyDeferredMoves(now);
                foreach (var host in _maps.Values) host.Map.Update(now);
                var t1 = _clock.Elapsed;
                foreach (var host in _maps.Values) host.Interest.Update(host.Map.Ships, now);
                var t2 = _clock.Elapsed;
                FlushAll();
                var t3 = _clock.Elapsed;
                _stats.AddTick((t1 - t0).TotalMilliseconds, (t2 - t1).TotalMilliseconds, (t3 - t2).TotalMilliseconds);
                SaveDue(now);
                CheckPilots(now);
                RetryLoads(now);
                ReportStats(now);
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

        // Leave the directory first, so no new player is sent here; then save everyone: the database is the only
        // thing that outlives this process.
        _directory.Release();
        foreach (var session in Players.ToList()) Save(session, NowMs, release: true);
        Log.Info($"Saving {_store.Pending} pilot(s)...");
        if (!_store.Drain(TimeSpan.FromSeconds(15))) Log.Error("Saving did not finish in time; recent progress may be lost.");
        _socialStore.Drain(TimeSpan.FromSeconds(5));
        _bus.Dispose();
        _net.Stop();
        Log.Info("Zone server stopped.");
        return true;
    }

    /// <summary>
    /// Registers this server's maps in the directory. The database may still be getting ready (the account API,
    /// started at the same time, applies the migrations), so that is retried for a while; a map that another live
    /// server hosts is not.
    /// </summary>
    private string? ClaimMaps(CancellationToken stop)
    {
        var giveUpAt = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (true)
        {
            try
            {
                return _directory.Claim();
            }
            catch (Exception e)
            {
                var reason = e.GetBaseException().Message;
                if (DateTime.UtcNow >= giveUpAt || stop.IsCancellationRequested)
                    return $"The map directory is unreachable: {reason}";
                Log.Warn($"The map directory is not ready ({reason}); retrying...");
                stop.WaitHandle.WaitOne(TimeSpan.FromSeconds(2));
            }
        }
    }

    // ---- Connection events ----

    private void OnConnectionRequest(ConnectionRequest request)
    {
        if (_net.ConnectedPeersCount >= _options.MaxPlayers)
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
        if (!_sessions.TryGetValue(peer.Id, out var session))
            return; // already ended (kicked)
        var transferred = session.IsTransferring;
        EndSession(session);
        Log.Info($"Peer {peer.Id} ({session.PlayerName ?? "not accepted"}) " +
                 (transferred ? "left for another server." : $"disconnected: {info.Reason}.") +
                 $" Online: {_sessionsByShip.Count}.");
    }

    /// <summary>
    /// Takes the session out of the game: saves the pilot, removes the ship. Runs at once when kicking, so a
    /// replacing login's load is queued after this save.
    /// </summary>
    private void EndSession(Session session)
    {
        _sessions.Remove(session.Peer.Id);
        if (session.PilotId != 0 && _sessionsByPilot.TryGetValue(session.PilotId, out var current) && current == session)
            _sessionsByPilot.Remove(session.PilotId);
        session.IsLoading = false;

        if (session.Ship is null) return; // never joined, or already handed over (and saved) to another server
        LogSkillXp(session);
        var pilotId = session.PilotId;
        Save(session, NowMs, release: true, done: _ => _social.OnLoggedOut(pilotId));
        LeaveMap(session);
    }

    private void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        if (!_sessions.TryGetValue(peer.Id, out var session))
            return;

        try
        {
            if (!PacketIO.TryReadType(reader, out var type))
            {
                Kick(session, ErrorCode.BadPacket, "Bilinmeyen paket.");
                return;
            }

            // Until its pilot is on the map, Hello is the only packet a client may send.
            if (!session.IsAccepted && type != PacketType.Hello)
            {
                if (!session.IsLoading && !session.IsTransferring)
                    Kick(session, ErrorCode.BadPacket, "Önce giriş paketi bekleniyordu.");
                return; // loading: ignore, the client will resend once it is in; transferring: it is leaving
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
                case PacketType.SelectTarget:
                    session.Host!.Map.SelectTarget(session.Ship!, SelectTargetPacket.Read(reader).TargetId, NowMs);
                    break;
                case PacketType.Attack:
                    var attack = AttackPacket.Read(reader);
                    if (attack.Rockets) session.Host!.Map.SetRocketAttack(session.Ship!, attack.Enabled, NowMs);
                    else session.Host!.Map.SetAttacking(session.Ship!, attack.Enabled, NowMs);
                    break;
                case PacketType.Weapons:
                    var weapons = WeaponsPacket.Read(reader);
                    session.Host!.Map.SetWeapons(session.Ship!, weapons.Weapons, weapons.On, weapons.OreId, NowMs);
                    break;
                case PacketType.HangarAction:
                    HandleHangarAction(session, HangarActionPacket.Read(reader));
                    break;
                case PacketType.CollectLoot:
                    session.Host!.Map.CollectLoot(session.Ship!, CollectLootPacket.Read(reader).LootId, NowMs);
                    break;
                case PacketType.CollectOre:
                    session.Host!.Map.CollectOre(session.Ship!, CollectOrePacket.Read(reader).OreId, NowMs);
                    break;
                case PacketType.HangarBulk:
                    HandleHangarBulk(session, HangarBulkPacket.Read(reader));
                    break;
                case PacketType.Storage:
                    HandleStorage(session, StoragePacket.Read(reader));
                    break;
                case PacketType.SaveFitting:
                    HandleSaveFitting(session, SaveFittingPacket.Read(reader));
                    break;
                case PacketType.UnlockSelling:
                    HandleUnlockSelling(session, UnlockSellingPacket.Read(reader));
                    break;
                case PacketType.Jump:
                    HandleJump(session, JumpPacket.Read(reader));
                    break;
                case PacketType.Warp:
                    HandleWarp(session, WarpPacket.Read(reader));
                    break;
                case PacketType.WarpCancel:
                    session.Host!.Map.CancelWarp(session.Ship!);
                    break;
                case PacketType.ChatSend:
                    _social.HandleChat(session, ChatSendPacket.Read(reader));
                    break;
                case PacketType.SocialAction:
                    _social.HandleAction(session, SocialActionPacket.Read(reader));
                    break;
                default:
                    Kick(session, ErrorCode.BadPacket, $"Beklenmeyen paket: {type}.");
                    break;
            }
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException)
        {
            // Truncated or malformed packet.
            Kick(session, ErrorCode.BadPacket, "Bozuk paket.");
        }
    }

    // ---- Joining ----

    private void HandleHello(Session session, HelloPacket hello)
    {
        if (session.IsAccepted || session.IsLoading || session.IsTransferring)
        {
            Kick(session, ErrorCode.BadPacket, "Giriş paketi iki kez gönderildi.");
            return;
        }
        if (hello.ProtocolVersion != NetConfig.ProtocolVersion)
        {
            Kick(session, ErrorCode.ProtocolMismatch,
                $"Oyun sürümü uyuşmuyor (istemci {hello.ProtocolVersion}, sunucu {NetConfig.ProtocolVersion}). Oyunu güncelle.");
            return;
        }

        var now = NowMs;
        var ticket = _tokens.ValidateTicket(hello.Ticket);
        if (ticket is null)
        {
            Kick(session, ErrorCode.InvalidTicket, "Giriş biletin geçersiz veya süresi dolmuş. Yeniden giriş yap.");
            return;
        }
        PruneUsedTickets(now);
        if (!_usedTickets.TryAdd(ticket.TicketId, now + (long)GameTokens.TicketLifetime.TotalMilliseconds + 10_000))
        {
            Kick(session, ErrorCode.InvalidTicket, "Bu giriş bileti zaten kullanılmış.");
            return;
        }

        // One pilot, one connection: a new login replaces the old one (e.g. after a crash).
        if (_sessionsByPilot.TryGetValue(ticket.PilotId, out var previous))
            Kick(previous, ErrorCode.LoggedInElsewhere, "Bu pilotla başka bir yerden giriş yapıldı.");

        session.PilotId = ticket.PilotId;
        session.AccountId = ticket.AccountId;
        session.PlayerName = ticket.PilotName;
        session.Carry = ticket.Handover ? ShipCarry.Deserialize(ticket.Carry) : null;
        session.IsHandover = ticket.Handover;
        session.LoadDeadlineMs = now + MaxLoadWaitMs;
        session.IsLoading = true;
        _sessionsByPilot[ticket.PilotId] = session;
        _store.Load(ticket.PilotId, result => OnPilotLoaded(session, result));
    }

    /// <summary>The database answered (game thread): put the pilot on its map, if that map is here.</summary>
    private void OnPilotLoaded(Session session, PilotLoadResult result)
    {
        if (!session.IsLoading || !_sessions.TryGetValue(session.Peer.Id, out var current) || current != session)
        {
            // Left (or was replaced) while loading. If the load took the online row and nobody here plays the
            // pilot now, give the row back (a replacing login's own load is queued and takes it again).
            if (result.Pilot is not null && !_sessionsByPilot.ContainsKey(session.PilotId))
                _store.Release(session.PilotId);
            return;
        }

        if (result.BusyOn is { } busyOn)
        {
            // Another server still plays this pilot: ask it to let go, then look again shortly.
            var now0 = NowMs;
            if (now0 >= session.LoadDeadlineMs)
            {
                session.IsLoading = false;
                Kick(session, ErrorCode.ServerError, "Pilotun başka bir sunucuda hâlâ açık. Biraz sonra yeniden dene.");
                return;
            }
            if (!session.AskedToRelease && busyOn.Length > 0)
            {
                session.AskedToRelease = true;
                _social.RequestRelease(session.PilotId, busyOn);
                Log.Info($"Pilot {session.PilotId} is still on server {busyOn}; asked it to let go.");
            }
            session.RetryLoadAtMs = now0 + LoadRetryIntervalMs;
            _loadRetries.Add(session);
            return;
        }
        session.IsLoading = false;

        if (result.Pilot is not { } pilot)
        {
            if (result.Refusal is { } refusal) Kick(session, ErrorCode.ServerError, refusal);
            else if (result.Failed) Kick(session, ErrorCode.ServerError, "Pilotun yüklenemedi. Biraz sonra yeniden dene.");
            else Kick(session, ErrorCode.InvalidTicket, "Pilot bulunamadı.");
            return;
        }

        var mapId = MapCatalog.Resolve(pilot.MapId, pilot.Faction);
        if (!_maps.TryGetValue(mapId, out var host))
        {
            // The account API sends pilots to their map's server; this happens when a handover's save failed, or a
            // ticket was used on the wrong server by hand. The client asks the API again.
            Kick(session, ErrorCode.WrongServer, $"{MapCatalog.Get(mapId).Name} başka bir sunucuda; yönlendiriliyorsun.");
            return;
        }

        Vector2? position = mapId == pilot.MapId && pilot.Position is { } saved
                                                 && float.IsFinite(saved.X) && float.IsFinite(saved.Y)
            ? host.Definition.Clamp(saved)
            : null;

        var now = NowMs;
        session.PlayerName = pilot.Name;
        session.Faction = pilot.Faction;
        session.Xp = session.SavedXp = pilot.Xp;
        session.Hangar = pilot.Hangar;
        session.Hangar.Skills.AllLinesOpen = _options.DevMode;
        session.Hangar.JobSpeed = _options.JobSpeed;
        session.SkillMeter.Start(session.Hangar.Skills, now);
        session.SavedCredits = pilot.Hangar.Credits;
        session.NextSaveMs = now + SaveIntervalMs;
        if (session.Carry is { } carry)
            Log.Info($"'{pilot.Name}' arrives from another server with: {carry.Describe()}");
        Enter(session, host, position, now);
        _social.OnEntered(session, freshLogin: !session.IsHandover);

        Log.Info($"Peer {session.Peer.Id} joined as '{pilot.Name}' (pilot {pilot.Id}, entity {session.Ship!.Id}) " +
                 $"on {host.Definition.Name}. Online: {_sessionsByShip.Count}.");
    }

    /// <summary>
    /// Puts the session's ship on <paramref name="host"/>'s map, with what it carried from its last one
    /// (<see cref="Session.Carry"/>), and tells the client where it is: Welcome, its hangar, then everything in view
    /// (its own ship included).
    /// </summary>
    private void Enter(Session session, MapHost host, Vector2? position, long now)
    {
        // Spawning announces the ship to the players around it; this session gets its own view after Welcome,
        // which must come first (all reliable-ordered).
        var carry = session.Carry;
        session.Carry = null;
        var ship = host.Map.SpawnPlayerShip(session.PlayerName!, now, position, session.Hangar, session.Faction,
            carry?.Health, session.Social.State.ClanTag);
        session.Host = host;
        session.Ship = ship;
        ship.Tally = session.SkillMeter.Tally;
        carry?.ApplyTo(session, ship, host.Map, now, UtcNowMs);
        session.SavedPosition = ship.PositionAt(now);
        _sessionsByShip[ship.Id] = session;
        // Those around saw it appear above, before it had its carry; whoever sees it from now on learns of it then (MapHost).
        if (carry is { Warped: true }) SendToObservers(ship, new WarpSignPacket(ship.Id, WarpSign.Arriving));

        Send(session, new WelcomePacket(ship.Id, host.Definition.Id, NetConfig.TickRate, now, session.PlayerName!,
            session.Faction, session.Xp, session.Credits));
        // Also a skill that rose in the last moments on the old map.
        if (CheckVisit(session) | QuestRules.CheckSkills(session.Hangar)) session.HangarDirty = true;
        Send(session, new HangarPacket(HangarError.None, session.Hangar));
        Send(session, new SellLockPacket(session.SellUnlocked));
        host.Interest.AddObserver(session, now); // queues a spawn for everything in view, its own ship included
        foreach (var ore in host.OrePackets) Enqueue(session, ore); // ore is seen map-wide
        foreach (var wreck in host.WreckPackets) Enqueue(session, wreck);
        Flush(session);
    }

    /// <summary>
    /// Takes the session's ship off its map (logout or a move to another map). Others in view see it vanish. What it
    /// takes along goes into <see cref="Session.Carry"/>; without <paramref name="keepHealth"/> (a respawn) the next
    /// ship comes repaired.
    /// </summary>
    private void LeaveMap(Session session, bool keepHealth = true, bool warped = false)
    {
        if (session.Ship is not { } ship || session.Host is not { } host) return;
        session.Carry = ShipCarry.Take(session, ship, host.Map, NowMs, keepHealth, UtcNowMs) with { Warped = warped };
        _sessionsByShip.Remove(ship.Id);
        host.Interest.RemoveObserver(session);
        host.Map.RemovePlayerShip(ship);
        session.Ship = null;
        session.Host = null;
        session.DeferredMoveTarget = null;
        _deferredMoves.Remove(session);
        PacketBatch.Begin(session.Outbox); // whatever was queued about the old map is no longer of use
    }

    /// <summary>Loads again the pilots another server was holding, once their turn has come.</summary>
    private void RetryLoads(long now)
    {
        for (var i = _loadRetries.Count - 1; i >= 0; i--)
        {
            var session = _loadRetries[i];
            var live = session.IsLoading && _sessions.TryGetValue(session.Peer.Id, out var current) && current == session;
            if (live && now < session.RetryLoadAtMs) continue;
            _loadRetries.RemoveAt(i);
            if (live) _store.Load(session.PilotId, result => OnPilotLoaded(session, result));
        }
    }

    /// <summary>
    /// Another server logs <paramref name="pilotId"/> in and asks the one holding it to let it go. If that is this
    /// server, the player is logged out (and saved, which frees its online row); a row without a player is freed.
    /// </summary>
    internal void OnReleaseRequested(long pilotId, string serverId)
    {
        if (serverId != _directory.ServerId) return;
        if (_sessionsByPilot.TryGetValue(pilotId, out var session))
            Kick(session, ErrorCode.LoggedInElsewhere, "Bu pilotla başka bir yerden giriş yapıldı.");
        else
            _store.Release(pilotId);
    }

    private void PruneUsedTickets(long now)
    {
        if (now < _nextTicketPruneMs) return;
        _nextTicketPruneMs = now + 10_000;
        foreach (var (id, expires) in _usedTickets)
            if (expires < now) _usedTickets.Remove(id);
    }

    // ---- Moving between maps ----

    private void HandleJump(Session session, JumpPacket jump)
    {
        var now = NowMs;
        if (now - session.LastJumpMs < MinJumpIntervalMs) return; // too frequent: drop
        session.LastJumpMs = now;

        var ship = session.Ship!;
        var map = session.Host!.Definition;
        if (ship.IsDead) return;
        if (map.Portal is not { } portal || !map.IsAtPortal(ship.PositionAt(now)))
        {
            Send(session, new NoticePacket("Başka sisteme geçmek için portala yaklaş."));
            return;
        }
        if (!portal.Exits.Contains(jump.MapId))
        {
            // Not kicked: a command sent just before an earlier one moved the ship may name a neighbour of the old system.
            Send(session, new NoticePacket("Bu portal oraya açılmıyor."));
            return;
        }
        if (!IsOpen(jump.MapId))
        {
            SayClosed(session, jump.MapId);
            return;
        }
        session.Host.Map.BeginWarp(ship, new WarpTarget(jump.MapId, null), now);
    }

    /// <summary>Whether some running server hosts the map.</summary>
    private bool IsOpen(int mapId) => _maps.ContainsKey(mapId) || _directory.Find(mapId) is not null;

    private void SayClosed(Session session, int mapId) =>
        Send(session, new NoticePacket($"{MapCatalog.Get(mapId).Name} şu an kapalı. Biraz sonra yeniden dene."));

    // ---- Warp (within a star system) ----

    private void HandleWarp(Session session, WarpPacket warp)
    {
        var now = NowMs;
        var ship = session.Ship!;
        var map = session.Host!.Map;
        if (ship.IsDead) return;
        if (!Enum.IsDefined(warp.Tower) || !WarpRules.CanReach(map.Definition.Id, warp.MapId))
        {
            // Not kicked: it may have been sent just before a portal took the ship to another system.
            Send(session, new NoticePacket("Oraya warp yapılamaz."));
            return;
        }
        if (!IsOpen(warp.MapId))
        {
            SayClosed(session, warp.MapId);
            return;
        }
        map.BeginWarp(ship, new WarpTarget(warp.MapId, warp.Tower), now);
    }

    /// <summary>
    /// The ship is ready and goes to its tower or to the other system's portal at once, wherever that map runs. It stays
    /// if that map has closed meanwhile.
    /// </summary>
    internal void OnWarpReady(ShipEntity ship, WarpTarget target)
    {
        if (SessionOf(ship) is not { Host: { } host } session) return;
        // Before the move: another server gets the pilot as saved here.
        if (IsOpen(target.MapId)) host.Map.Leaving(ship, NowMs);
        if (!MoveToMap(session, target.MapId, target.Position, keepHealth: true, warped: true)) SayClosed(session, target.MapId);
    }

    /// <summary>
    /// A player destroyed away from its faction's bases comes back at the nearer base (<see cref="MapCatalog.RespawnMapFor"/>).
    /// If that map is not reachable right now, it comes back where it is instead.
    /// </summary>
    internal void OnRespawnDue(MapHost host, ShipEntity ship)
    {
        if (SessionOf(ship) is not { } session)
        {
            host.Map.Respawn(ship, NowMs);
            return;
        }

        var home = MapCatalog.RespawnMapFor(session.Faction, host.Definition.Id);
        if (MoveToMap(session, home, MapCatalog.Get(home).RandomSpawnPoint(_random), keepHealth: false)) return;
        host.Map.Respawn(ship, NowMs);
        Send(session, new NoticePacket($"{MapCatalog.Get(home).Name} şu an kapalı; burada yeniden doğdun."));
    }

    /// <summary>
    /// Sends the session's pilot to <paramref name="mapId"/> at <paramref name="position"/>. On this server the ship
    /// moves over at once (and the change is saved); on another one the pilot is saved there and the client is
    /// told to follow. Returns false, changing nothing, if no running server hosts the map.
    /// </summary>
    /// <param name="keepHealth">The ship keeps its damage (a warp, a portal); false: it comes repaired (a respawn).</param>
    /// <param name="warped">It comes by a warp or a portal, which everyone near its arrival sees.</param>
    private bool MoveToMap(Session session, int mapId, Vector2 position, bool keepHealth, bool warped = false)
    {
        var now = NowMs;
        var from = session.Host!.Definition.Name;
        if (_maps.TryGetValue(mapId, out var target))
        {
            LeaveMap(session, keepHealth, warped);
            Enter(session, target, position, now);
            // A map change is kept at once; then friends and group see the new map.
            Save(session, now, done: _ => _social.OnEntered(session, freshLogin: false));
            Log.Info($"'{session.PlayerName}' moved from {from} to {target.Definition.Name}.");
            return true;
        }

        if (_directory.Find(mapId) is not var (host, port)) return false;

        LogSkillXp(session);
        // Single writer: the other server loads the pilot only after this save is in the database, which is why
        // the client hears about the transfer only once it is done.
        var snapshot = TakeSnapshot(session, mapId, position, release: true);
        LeaveMap(session, keepHealth, warped);
        session.IsTransferring = true;
        _store.Save(snapshot, ok => OnHandoverSaved(session, ok, mapId, host, port));
        Log.Info($"'{session.PlayerName}' is leaving {from} for {MapCatalog.Get(mapId).Name} on {host}:{port}.");
        return true;
    }

    /// <summary>
    /// The pilot's new map is saved (game thread): give the client its ticket for the other server, with what the
    /// pilot carries along (<see cref="Session.Carry"/>) signed inside.
    /// </summary>
    private void OnHandoverSaved(Session session, bool saved, int mapId, string host, int port)
    {
        if (!_sessions.TryGetValue(session.Peer.Id, out var current) || current != session)
            return; // gone meanwhile; it will log in on the new map anyway
        if (!saved)
        {
            Kick(session, ErrorCode.ServerError, "Harita geçişi kaydedilemedi. Yeniden giriş yap.");
            return;
        }
        var ticket = _tokens.CreateTicket(session.AccountId, session.PilotId, session.PlayerName!, handover: true,
            carry: session.Carry?.Serialize());
        Send(session, new TransferPacket(host, port, ticket));
        Log.Info($"'{session.PlayerName}' handed over to {host}:{port} ({MapCatalog.Get(mapId).Name}), carrying: " +
                 (session.Carry?.Describe() ?? "nothing"));
    }

    // ---- Saving ----

    /// <summary>Queues a save for players whose turn has come (each every <see cref="SaveIntervalMs"/>).</summary>
    private void SaveDue(long now)
    {
        foreach (var session in Players)
        {
            if (now < session.NextSaveMs) continue;
            session.NextSaveMs = now + SaveIntervalMs;
            Save(session, now, onlyIfChanged: true);
        }
    }

    /// <param name="release">The pilot leaves this server: its online row goes with this save.</param>
    /// <param name="done">Runs on the game thread once the save is in the database (or failed).</param>
    private void Save(Session session, long now, bool onlyIfChanged = false, bool release = false,
        Action<bool>? done = null)
    {
        if (session.PilotId == 0) return;
        int mapId;
        Vector2 position;
        if (session is { Ship: { } ship, Host: { } host }) (mapId, position) = (host.Definition.Id, ship.PositionAt(now));
        else return;
        if (onlyIfChanged && session.Xp == session.SavedXp && session.Credits == session.SavedCredits
            && !session.HangarDirty && session.UnsavedLedger.Count == 0
            && Vector2.Distance(position, session.SavedPosition) < 1f)
            return;

        _store.Save(TakeSnapshot(session, mapId, position, release), done);
    }

    /// <summary>The pilot's progress to save, at <paramref name="mapId"/>/<paramref name="position"/>; marks it saved.</summary>
    private static PilotSnapshot TakeSnapshot(Session session, int mapId, Vector2 position, bool release = false)
    {
        var ledger = new List<LedgerEntry>(session.UnsavedLedger);
        if (session.UnsavedCredits != 0 || session.UnsavedEter != 0)
            ledger.Add(new LedgerEntry(PilotTransactionKinds.NpcRewards,
                new Payment(Credits: session.UnsavedCredits, Eter: session.UnsavedEter), $"{session.UnsavedKills} kills"));
        var snapshot = new PilotSnapshot(session.PilotId, session.Xp, session.Credits, mapId, position,
            HangarJson.Write(session.Hangar), ledger, release);
        session.SavedXp = session.Xp;
        session.SavedCredits = session.Credits;
        session.SavedPosition = position;
        session.UnsavedCredits = 0;
        session.UnsavedEter = 0;
        session.UnsavedKills = 0;
        session.UnsavedLedger.Clear();
        session.HangarDirty = false;
        return snapshot;
    }

    // ---- Hangar ----

    /// <summary>
    /// A shop, hangar or ammunition command. Buying formations, putting free XP into skills, choosing ammunition
    /// and keeping named fittings work anywhere; what has a place (items, drones, pets) is bought and sold at a station, from
    /// what is there and on the ship; ships are bought and changed, and things fitted, only at a base.
    /// The client always gets the resulting hangar back, with the error if the action was refused.
    /// </summary>
    private void HandleHangarAction(Session session, HangarActionPacket action)
    {
        var now = NowMs;
        if (now - session.LastHangarActionMs < MinHangarActionIntervalMs) return; // too frequent: drop
        session.LastHangarActionMs = now;

        var ship = session.Ship!;
        var map = session.Host!.Map;
        var hangar = session.Hangar;
        if (action.Action == HangarActionType.DevTeleport)
        {
            DevTeleport(session, action.Arg);
            return;
        }
        Locate(session, now);
        HangarResult result;
        if (action.Action == HangarActionType.SelectAmmo)
            result = HangarRules.SelectAmmo(hangar, (AmmoType)action.Arg);
        else if (action.Action == HangarActionType.DevGrantCredits)
            result = DevGrant(session, action.Arg);
        else if (action.Action == HangarActionType.DevGrantEter)
            result = DevGrantEter(session, action.Arg);
        else if (action.Action == HangarActionType.DevGrantXp)
            result = DevGrantXp(session, action.Arg);
        else if (action.Action == HangarActionType.DevTakeBackXp)
            result = DevTakeBackXp(session, action.Arg, action.Count);
        else if (action.Action == HangarActionType.DevGrantMaterials)
            result = DevGrantMaterials(session, action.Arg);
        else if (action.Action == HangarActionType.DevBringAll)
            result = DevBringAll(session);
        else if (action.Action == HangarActionType.DismissMoveNotice)
        {
            hangar.Notice = null;
            result = HangarError.None;
        }
        else if (action.Action == HangarActionType.DevOpenLines)
            result = DevOpenLines(session, action.Count != 0);
        else if (ship.IsDead)
            result = HangarError.ShipDestroyed;
        else if (action.Action == HangarActionType.BuyShip)
            result = HangarRules.BuyShip(hangar, (ShipType)action.Arg);
        else if (action.Action == HangarActionType.BuyBlueprint)
            result = IndustryRules.BuyBlueprint(hangar, Product.FromId(action.Arg));
        else if (action.Action == HangarActionType.DiscardBlueprint)
            result = IndustryRules.DiscardCopy(hangar, action.Arg);
        else if (action.Action == HangarActionType.BuyItem)
            result = HangarRules.BuyItem(hangar, (ItemType)action.Arg, action.Count);
        else if (action.Action == HangarActionType.BuyAmmo)
            result = HangarRules.BuyAmmo(hangar, (AmmoType)action.Arg, action.Count, intoHold: action.Target == 1);
        else if (action.Action == HangarActionType.SetRefill)
            result = AmmoRules.SetRefill(hangar, (AmmoType)action.Arg, action.Count, action.Ship);
        else if (action.Action == HangarActionType.BuyFormation)
            result = HangarRules.BuyFormation(hangar, (FormationType)action.Arg);
        else if (action.Action == HangarActionType.SelectFormation)
            result = HangarRules.SelectFormation(hangar, (FormationType)action.Arg);
        else if (action.Action == HangarActionType.BuyPet)
            result = HangarRules.BuyPet(hangar, action.Count);
        else if (action.Action == HangarActionType.BuyPetModule)
            result = HangarRules.BuyPetModule(hangar, (PetModule)action.Arg, action.Count);
        else if (action.Action == HangarActionType.SetPetModule)
            result = HangarRules.SetPetModule(hangar, (PetModule)action.Arg);
        else if (action.Action == HangarActionType.SetPetCollect)
            result = HangarRules.SetPetCollect(hangar, (PetCollectGroup)action.Arg);
        else if (action.Action == HangarActionType.LaunchPet)
        {
            // Target (module + 1) switches the module on the way out, in the same command.
            result = action.Count != 0 && action.Target > 0
                ? HangarRules.SetPetModule(hangar, (PetModule)(action.Target - 1))
                : HangarError.None;
            if (result.Ok) result = map.LaunchPet(ship, action.Count != 0, now);
        }
        else if (action.Action == HangarActionType.BuyDrone)
            result = HangarRules.BuyDrone(hangar, (DroneType)action.Arg, action.Count);
        else if (action.Action is HangarActionType.SellDrone or HangarActionType.SellItem && !session.SellUnlocked)
            result = HangarError.SellLocked;
        else if (action.Action == HangarActionType.SellDrone)
            result = HangarRules.SellDrone(hangar, action.Arg);
        else if (action.Action == HangarActionType.SellItem)
            result = HangarRules.SellItem(hangar, action.Arg);
        else if (action.Action == HangarActionType.InvestXp)
            result = SkillRules.Invest(hangar, (SkillType)action.Arg, action.Count);
        else if (action.Action == HangarActionType.AcceptQuest)
        {
            // Quests are handed out at stations (the outpost's too); the rest of them anywhere.
            result = map.Definition.IsAtStation(ship.PositionAt(now))
                ? QuestRules.Accept(hangar.Quests, action.Arg)
                : HangarError.NotDocked;
            if (result.Ok)
            {
                CheckVisit(session);
                QuestRules.CheckSkills(hangar);
            }
        }
        else if (action.Action == HangarActionType.AbandonQuest)
            result = QuestRules.Abandon(hangar.Quests, action.Arg);
        else if (action.Action == HangarActionType.ClaimQuest)
            result = ClaimQuest(session, action.Arg);
        else if (action.Action == HangarActionType.UseMaterial)
            result = HangarRules.UseMaterial(hangar, (MaterialType)action.Arg, action.Count);
        else if (action.Action == HangarActionType.DeleteFitting)
            result = SavedFittingRules.Delete(hangar, action.Arg);
        else if (action.Action == HangarActionType.SellMaterials)
            // Anywhere at a station (the outpost's too, where pirate materials turn into energy).
            result = hangar.Station != 0
                ? HangarRules.SellMaterials(hangar, (MaterialType)action.Arg, action.Count, map.Definition.Outpost)
                : HangarError.NotDocked;
        else if (action.Action == HangarActionType.PetTransfer)
            // A pet out in space has to be next to the ship; one put away (or being repaired) is aboard anyway.
            result = PetInReach(map, ship, now)
                ? HangarRules.TransferMaterial(hangar, (MaterialType)action.Arg, action.Count, toPet: action.Target == 1)
                : HangarError.PetTooFar;
        else if (hangar.Station == 0)
            result = HangarError.NotDocked;
        else if (map.Definition.Outpost)
            result = action.Action is HangarActionType.Refine
                or HangarActionType.StartJob or HangarActionType.CollectJobs or HangarActionType.CancelJob
                or HangarActionType.StartResearch or HangarActionType.CopyBlueprint or HangarActionType.Dismantle
                ? HangarError.NoDepot
                : HangarError.NoHangar;
        else
            result = action.Action switch
            {
                HangarActionType.Refine => IndustryRules.Refine(hangar, (PartType)action.Arg, action.Count, XpFactor),
                HangarActionType.StartJob => IndustryRules.StartJob(hangar, action.Arg, action.Count),
                HangarActionType.CollectJobs => IndustryRules.Collect(hangar, action.Arg, XpFactor),
                HangarActionType.CancelJob => IndustryRules.Cancel(hangar, action.Arg),
                HangarActionType.StartResearch => IndustryRules.StartResearch(hangar, action.Arg, (JobKind)action.Target, action.Count),
                HangarActionType.CopyBlueprint => IndustryRules.StartCopying(hangar, action.Arg, action.Count, action.Target),
                HangarActionType.Dismantle => IndustryRules.Dismantle(hangar, (ItemType)action.Arg, action.Count),
                HangarActionType.TakeStarter => HangarRules.TakeStarter(hangar),
                HangarActionType.ActivateShip => HangarRules.ActivateShip(hangar, new ShipId(action.Arg)),
                HangarActionType.Equip => HangarRules.Equip(hangar, action.Arg, action.Ship),
                HangarActionType.Unequip => HangarRules.Unequip(hangar, action.Arg, action.Ship),
                HangarActionType.UnequipAll => HangarRules.UnequipAll(hangar, action.Ship),
                HangarActionType.ApplyFitting => SavedFittingRules.Apply(hangar, action.Arg, action.Ship),
                HangarActionType.BuyMissing => SavedFittingRules.BuyMissing(hangar, action.Arg, action.Ship),
                HangarActionType.Rebuy => HangarRules.Rebuy(hangar, action.Arg),
                HangarActionType.EquipDrone => HangarRules.EquipDrone(hangar, action.Arg, action.Target, action.Ship),
                HangarActionType.SetShipDrone => HangarRules.SetShipDrone(hangar, action.Arg, action.Count != 0, action.Ship),
                HangarActionType.SetShipPet => HangarRules.SetShipPet(hangar, action.Arg, action.Count != 0, action.Ship),
                HangarActionType.FitPetModule => HangarRules.FitPetModule(hangar, (PetModule)action.Arg, action.Count != 0, action.Ship),
                HangarActionType.EquipPet => HangarRules.EquipPet(hangar, action.Arg, action.Ship),
                HangarActionType.UnequipPet => HangarRules.UnequipPet(hangar, action.Arg, action.Ship),
                _ => HangarError.UnknownItem,
            };

        if (result.Ok)
        {
            session.HangarDirty = true;
            Record(session, result);
            if (result.LoadoutChanged) map.ApplyLoadout(ship, now);
            else map.RefreshPet(ship);
            if (action.Action is not (HangarActionType.SelectAmmo
                or HangarActionType.SelectFormation or HangarActionType.SetPetModule
                or HangarActionType.SetPetCollect or HangarActionType.LaunchPet))
                Save(session, now); // purchases and used materials are kept at once
        }
        Send(session, new HangarPacket(result.Error, hangar, result.Missing));
    }

    /// <summary>
    /// Putting several things on a ship, taking them off or selling them at once (picked together in the inventory or the
    /// equipment): the same rules as one by one (fitting at the station only, selling once unlocked). What cannot go is
    /// skipped; the first refusal is reported.
    /// </summary>
    private void HandleHangarBulk(Session session, HangarBulkPacket bulk)
    {
        var now = NowMs;
        if (now - session.LastHangarActionMs < MinHangarActionIntervalMs) return; // too frequent: drop
        session.LastHangarActionMs = now;
        var ship = session.Ship!;
        var map = session.Host!.Map;
        var hangar = session.Hangar;
        Locate(session, now);
        var error = HangarError.None;
        var missing = default(Requirement);
        var changed = false;
        if (ship.IsDead) error = HangarError.ShipDestroyed;
        else if (bulk.Action == HangarActionType.SellItem && !session.SellUnlocked) error = HangarError.SellLocked;
        else if (hangar.Station == 0) error = HangarError.NotDocked;
        else if (bulk.Action != HangarActionType.SellItem && map.Definition.Outpost)
            error = HangarError.NoHangar;
        else if (bulk.Action != HangarActionType.SellItem)
        {
            var result = bulk.Action switch
            {
                HangarActionType.PutOn => LoadoutRules.PutOn(hangar, bulk.ItemIds, bulk.Target, bulk.Ship),
                HangarActionType.TakeOff => LoadoutRules.TakeOff(hangar, bulk.ItemIds, bulk.Ship),
                _ => HangarError.UnknownItem,
            };
            changed = result.Ok;
            (error, missing) = (result.Error, result.Missing);
            if (result.LoadoutChanged) map.ApplyLoadout(ship, now);
        }
        else
            foreach (var id in bulk.ItemIds)
            {
                var result = hangar.FindDrone(id) is not null ? HangarRules.SellDrone(hangar, id) : HangarRules.SellItem(hangar, id);
                if (result.Ok)
                {
                    changed = true;
                    Record(session, result);
                }
                else if (error == HangarError.None) (error, missing) = (result.Error, result.Missing);
                if (result.LoadoutChanged) map.ApplyLoadout(ship, now);
            }
        if (changed)
        {
            map.RefreshPet(ship);
            session.HangarDirty = true;
            Save(session, now);
        }
        Send(session, new HangarPacket(error, hangar, missing));
    }

    /// <summary>Keeping a named fitting, a new one or in place of an older one (<see cref="SavedFittingRules.Save"/>); anywhere.</summary>
    private void HandleSaveFitting(Session session, SaveFittingPacket packet)
    {
        var now = NowMs;
        if (now - session.LastHangarActionMs < MinHangarActionIntervalMs) return; // too frequent: drop
        session.LastHangarActionMs = now;
        Locate(session, now);
        var result = SavedFittingRules.Save(session.Hangar, packet.Fitting);
        if (result.Ok)
        {
            session.HangarDirty = true;
            Save(session, now);
        }
        Send(session, new HangarPacket(result.Error, session.Hangar, result.Missing));
    }

    /// <summary>
    /// Moving things picked in the inventory, or selling the materials among them (<see cref="StorageRules"/>): between the holds of the
    /// ship and its pet anywhere, with everything else where it is kept.
    /// </summary>
    private void HandleStorage(Session session, StoragePacket packet)
    {
        var now = NowMs;
        if (now - session.LastHangarActionMs < MinHangarActionIntervalMs) return; // too frequent: drop
        session.LastHangarActionMs = now;
        var ship = session.Ship!;
        var map = session.Host!.Map;
        var hangar = session.Hangar;
        Locate(session, now);
        HangarResult result = HangarError.None;
        if (ship.IsDead) result = HangarError.ShipDestroyed;
        else if ((IsActivePet(packet.From) || IsActivePet(packet.To)) && !PetInReach(map, ship, now)) result = HangarError.PetTooFar;
        else if (!hangar.AtBase && packet.Ids.Any(id => StorageRules.IsOnShip(hangar, id))) // things come off a ship only at a base
            result = hangar.Station == 0 ? HangarError.NotDocked : HangarError.NoHangar;
        if (result.Ok)
            result = packet.Sell
                ? StorageRules.Sell(hangar, packet.Goods, packet.From, map.Definition.Outpost)
                : StorageRules.Move(hangar, packet.Ids, packet.Goods, packet.From, packet.To);
        if (result.Ok)
        {
            session.HangarDirty = true;
            Record(session, result);
            if (result.LoadoutChanged) map.ApplyLoadout(ship, now);
            else map.RefreshPet(ship);
            Save(session, now);
        }
        Send(session, new HangarPacket(result.Error, hangar, result.Missing));

        bool IsActivePet(Place place) => place.Kind == PlaceKind.Pet && place.Id == hangar.ActivePet?.Id;
    }

    /// <summary>Tells the pilot's hangar which station the ship is at, which decides what the pilot can reach: never the client's word.</summary>
    private static void Locate(Session session, long now)
    {
        var map = session.Host!.Definition;
        session.Hangar.Station = map.IsAtStation(session.Ship!.PositionAt(now)) ? map.Id : 0;
    }

    /// <summary>Whether materials can pass to and from the pet: one out in space has to be next to the ship, one put away is aboard.</summary>
    private static bool PetInReach(Map map, ShipEntity ship, long now) =>
        map.PetOf(ship) is not { IsDead: false } pet
        || Vector2.Distance(pet.PositionAt(now), ship.PositionAt(now)) <= PetCatalog.TransferRange;

    /// <summary>
    /// Puts what a hangar action paid or received, in whatever currency, into the pilot's transaction log: a
    /// purchase is a purchase whether it was paid with credits, Eter or Energy.
    /// </summary>
    private static void Record(Session session, HangarResult result)
    {
        if (result.Spent.IsNone)
        {
            // Nothing paid, but what production made or used up must be there to put a lost hangar together again.
            foreach (var line in IndustryRules.LogLines(result.Reference))
                session.UnsavedLedger.Add(new LedgerEntry(PilotTransactionKinds.Production, default, line));
            return;
        }
        var kind = result.Reference.StartsWith("quest:", StringComparison.Ordinal) ? PilotTransactionKinds.QuestReward
            : result.Spent.IsSpending ? PilotTransactionKinds.Purchase
            : PilotTransactionKinds.Sale;
        session.UnsavedLedger.Add(new LedgerEntry(kind, -result.Spent, Cut(result.Reference)));
    }

    private void HandleUnlockSelling(Session session, UnlockSellingPacket unlock)
    {
        if (_tokens.ValidateSellUnlock(unlock.Token) is { } accountId && accountId == session.AccountId)
            session.SellUnlocked = true;
        Send(session, new SellLockPacket(session.SellUnlocked));
    }

    private HangarResult DevGrant(Session session, int credits)
    {
        if (!_options.DevMode) return HangarError.NotAllowed;
        if (credits < 1 || credits > MaxDevGrant) return HangarError.InvalidCount;
        session.Hangar.Credits += credits;
        session.UnsavedLedger.Add(new LedgerEntry(PilotTransactionKinds.DevGrant, new Payment(Credits: credits), "dev"));
        Log.Info($"Development grant: '{session.PlayerName}' +{credits} credits.");
        return HangarError.None;
    }

    /// <summary>
    /// Development servers only: sends the pilot's ship to any map at once (near its middle), for testing. Says why
    /// not otherwise.
    /// </summary>
    private void DevTeleport(Session session, int mapId)
    {
        var refusal = !_options.DevMode ? "Test ışınlanması yalnızca geliştirme sunucusunda."
            : session.Ship!.IsDead ? "Gemin yok edildi."
            : MapCatalog.Find(mapId) is null ? "Böyle bir harita yok."
            : session.Host!.Definition.Id == mapId ? "Zaten bu haritadasın."
            : null;
        if (refusal is null && !MoveToMap(session, mapId, MapCatalog.Get(mapId).RandomSpawnPoint(_random), keepHealth: true))
            refusal = $"{MapCatalog.Get(mapId).Name} şu an kapalı.";
        if (refusal is not null) Send(session, new NoticePacket(refusal));
        else Log.Info($"Development teleport: '{session.PlayerName}' to {MapCatalog.Get(mapId).Name}.");
    }

    private HangarResult DevGrantEter(Session session, int eter)
    {
        if (!_options.DevMode) return HangarError.NotAllowed;
        if (eter < 1 || eter > MaxDevGrant) return HangarError.InvalidCount;
        session.Hangar.Eter += eter;
        session.UnsavedLedger.Add(new LedgerEntry(PilotTransactionKinds.DevGrant, new Payment(Eter: eter), "dev"));
        Log.Info($"Development grant: '{session.PlayerName}' +{eter} Eter.");
        return HangarError.None;
    }

    /// <summary>Development servers only: that many units of every material into the station's inventory, or out in space into the hold.</summary>
    private HangarResult DevGrantMaterials(Session session, int units)
    {
        if (!_options.DevMode) return HangarError.NotAllowed;
        if (units < 1 || units > MaxDevGrant) return HangarError.InvalidCount;
        var hangar = session.Hangar;
        foreach (var type in MaterialCatalog.All)
            hangar.StoreAt(hangar.Storage)!.Add(type, units);
        Log.Info($"Development grant: '{session.PlayerName}' +{units} of every material.");
        return HangarError.None;
    }

    /// <summary>Development servers only: everything kept at other stations, and the ships parked there, comes to this base.</summary>
    private HangarResult DevBringAll(Session session)
    {
        if (!_options.DevMode) return HangarError.NotAllowed;
        if (!session.Hangar.AtBase) return session.Hangar.Station == 0 ? HangarError.NotDocked : HangarError.NoHangar;
        StorageRules.BringAll(session.Hangar);
        Log.Info($"Development: '{session.PlayerName}' brings everything to {session.Host!.Definition.Name}.");
        return HangarError.None;
    }

    /// <summary>Development servers only: free XP to put into skills, or (negative) takes some of it away again.</summary>
    private HangarResult DevGrantXp(Session session, int xp)
    {
        if (!_options.DevMode) return HangarError.NotAllowed;
        if (xp is 0 or < -MaxDevGrant or > MaxDevGrant) return HangarError.InvalidCount;
        var skills = session.Hangar.Skills;
        skills.FreeXp = Math.Max(0, skills.FreeXp + xp);
        Log.Info($"Development grant: '{session.PlayerName}' {xp:+0;-0} free XP.");
        return HangarError.None;
    }

    /// <summary>Development servers only: takes XP out of a skill (0: out of all of them) back into the free XP.</summary>
    private HangarResult DevTakeBackXp(Session session, int skill, int amount)
    {
        if (!_options.DevMode) return HangarError.NotAllowed;
        Log.Info($"Development: '{session.PlayerName}' takes back {(skill == 0 ? "all skill XP" : $"{amount} XP of {(SkillType)skill}")}.");
        return skill == 0
            ? SkillRules.TakeBackAll(session.Hangar)
            : SkillRules.TakeBack(session.Hangar, (SkillType)skill, amount);
    }

    /// <summary>
    /// Development servers only: opens the lines that are still closed (rockets, drones, the pet) for the pilot, or
    /// closes them again to see the game as it will be. Lasts until the pilot leaves this server.
    /// </summary>
    private HangarResult DevOpenLines(Session session, bool open)
    {
        if (!_options.DevMode) return HangarError.NotAllowed;
        session.Hangar.Skills.AllLinesOpen = open;
        return new HangarResult(HangarError.None, LoadoutChanged: true);
    }

    private void HandleMoveTo(Session session, MoveToPacket move)
    {
        if (!float.IsFinite(move.X) || !float.IsFinite(move.Y))
        {
            Kick(session, ErrorCode.BadPacket, "Geçersiz hareket hedefi.");
            return;
        }

        var now = NowMs;
        var target = new Vector2(move.X, move.Y);
        if (now - session.LastMoveCommandMs < MinMoveCommandIntervalMs)
        {
            // Too frequent (e.g. two commands bunched up on the way): keep only the latest and apply it later.
            session.DeferredMoveTarget = target;
            _deferredMoves.Add(session);
            return;
        }
        session.DeferredMoveTarget = null;
        _deferredMoves.Remove(session);
        session.LastMoveCommandMs = now;
        session.Host!.Map.MoveTo(session.Ship!, target, now);
    }

    /// <summary>Applies move commands that were held back by the rate limit, once their interval has passed.</summary>
    private void ApplyDeferredMoves(long now)
    {
        if (_deferredMoves.Count == 0) return;
        _deferredMoves.RemoveWhere(session =>
        {
            if (now - session.LastMoveCommandMs < MinMoveCommandIntervalMs) return false;
            if (session.DeferredMoveTarget is { } target && session.Ship is { } ship && session.Host is { } host)
            {
                session.LastMoveCommandMs = now;
                host.Map.MoveTo(ship, target, now);
            }
            session.DeferredMoveTarget = null;
            return true;
        });
    }

    // ---- Map events that concern the player (called by the map hosts) ----

    /// <summary>The session playing <paramref name="ship"/>, if it is a connected player's.</summary>
    internal Session? SessionOf(ShipEntity ship) => _sessionsByShip.GetValueOrDefault(ship.Id);

    /// <summary>Skill XP is multiplied by this (test servers).</summary>
    internal double XpFactor => _options.XpFactor;

    /// <summary>Every player on this server's maps.</summary>
    internal IEnumerable<Session> Players => _sessionsByShip.Values;

    /// <summary>The session playing <paramref name="pilotId"/> on one of this server's maps, if any.</summary>
    internal Session? Player(long pilotId) =>
        _sessionsByPilot.TryGetValue(pilotId, out var session) && session.Ship is not null ? session : null;

    internal void OnRewarded(ShipEntity player, int xp, int credits, int eter)
    {
        if (SessionOf(player) is not { } owner) return;
        owner.Xp += xp;
        owner.Hangar.Credits += credits;
        owner.Hangar.Eter += eter;
        owner.UnsavedCredits += credits;
        owner.UnsavedEter += eter;
        owner.UnsavedKills++;
        if (eter != 0) owner.HangarDirty = true;
        Send(owner, new RewardPacket(xp, credits, owner.Xp, owner.Credits, eter, owner.Hangar.Eter));
    }

    internal void OnLootDropped(ShipEntity owner, Loot loot)
    {
        if (SessionOf(owner) is { } session)
            Enqueue(session, new LootPacket(loot.Id, loot.Position.X, loot.Position.Y, loot.Blueprint is not null));
    }

    /// <summary>A loot box is gone (what was collected is already in the owner's hold).</summary>
    internal void OnLootGone(ShipEntity? owner, Loot loot, bool collected)
    {
        if (owner is null || SessionOf(owner) is not { } session) return;
        Enqueue(session, new LootGonePacket(loot.Id, collected));
    }

    /// <summary>The pilot's hold is full: says so (at most every few seconds).</summary>
    internal void OnCargoFull(ShipEntity ship)
    {
        if (SessionOf(ship) is not { } session || NowMs < session.CargoFullNoticeMs) return;
        session.CargoFullNoticeMs = NowMs + 3000;
        Send(session, new NoticePacket("Depo dolu: daha fazlası alınamıyor."));
    }

    /// <summary>Skills or quests moved on in play: the pilot sees them, and they are kept with the hangar.</summary>
    internal void OnProgressChanged(ShipEntity ship, IReadOnlyCollection<SkillType> raised, IReadOnlyCollection<ItemType> mastered)
    {
        if (SessionOf(ship) is not { } session) return;
        session.HangarDirty = true;
        foreach (var skill in raised)
            Log.Info($"'{session.PlayerName}': {SkillCatalog.Get(skill).Name} rose to level {session.Hangar.Skills.Level(skill)}.");
        foreach (var type in mastered)
            Log.Info($"'{session.PlayerName}': {ItemCatalog.Get(type).Name} mastery rose to level {Mastery.Level(session.Hangar.Skills, type)}.");
        if (session.SkillMeter.IsDue(NowMs)) LogSkillXp(session);
        Enqueue(session, new ProgressPacket(session.Hangar.Skills, session.Hangar.Quests));
    }

    /// <summary>
    /// The quests that ask the pilot to reach a map of its faction move on when it is there (on entering, or when
    /// taking one while there). Returns whether any did.
    /// </summary>
    private static bool CheckVisit(Session session)
    {
        if (session.Host is not { } host || host.Definition.Owner != session.Faction) return false;
        return QuestRules.Progress(session.Hangar.Quests, QuestGoal.VisitMap, MapCatalog.NumberOf(host.Definition.Id), 1);
    }

    /// <summary>Pays a finished quest: the XP is the pilot's, the rest goes into the hangar.</summary>
    private HangarResult ClaimQuest(Session session, int id)
    {
        var eterBefore = session.Hangar.Eter;
        var result = QuestRules.Claim(session.Hangar, id, out var xp);
        if (!result.Ok) return result;
        session.Xp += xp;
        Send(session, new RewardPacket(xp, (int)-result.Spent.Credits, session.Xp, session.Credits,
            (int)(session.Hangar.Eter - eterBefore), session.Hangar.Eter));
        Log.Info($"'{session.PlayerName}' finished quest {id}.");
        return result;
    }

    /// <summary>How much XP an hour the pilot's skills learnt lately, for balancing.</summary>
    private void LogSkillXp(Session session)
    {
        if (session.SkillMeter.Report(session.Hangar.Skills, NowMs) is { } learnt)
            Log.Info($"'{session.PlayerName}' skill XP per hour on {session.Host?.Definition.Name}: {learnt}.");
    }

    /// <summary>A blueprint copy came out of a box: saved at once, as what is bought.</summary>
    internal void OnBlueprintFound(ShipEntity owner, string reference)
    {
        if (SessionOf(owner) is not { } session) return;
        session.HangarDirty = true;
        Record(session, new HangarResult(HangarError.None, Reference: reference));
        Save(session, NowMs);
        Send(session, new HangarPacket(HangarError.None, session.Hangar));
    }

    /// <summary>Things out of a wreck are in the pilot's hold now: saved at once, as what is bought.</summary>
    internal void OnWreckTaken(ShipEntity taker, Wreck wreck, string reference)
    {
        if (SessionOf(taker) is not { } session) return;
        Log.Info($"'{session.PlayerName}' took from the wreck of '{wreck.PilotName}': {reference}.");
        session.UnsavedLedger.Add(new LedgerEntry(PilotTransactionKinds.Wreck, default, Cut($"wreck:{wreck.PilotName}:{reference}")));
        session.HangarDirty = true;
        Save(session, NowMs);
        Send(session, new HangarPacket(HangarError.None, session.Hangar));
        Send(session, new NoticePacket(wreck.PilotName == session.PlayerName ? "Enkazından alınanlar depoda." : $"{wreck.PilotName} adlı pilotun enkazından alınanlar depoda."));
    }

    private static string Cut(string reference) => reference.Length <= MaxReferenceLength ? reference : reference[..MaxReferenceLength];

    internal void OnMaterialsChanged(ShipEntity ship)
    {
        if (SessionOf(ship) is not { } session) return;
        session.HangarDirty = true;
        Enqueue(session, new MaterialsPacket(session.Hangar));
    }

    private long _nextPilotCheckMs;

    /// <summary>About once a second, what goes on for every pilot by itself: boosts end, and ships that reached a station fill up.</summary>
    private void CheckPilots(long now)
    {
        if (now < _nextPilotCheckMs) return;
        _nextPilotCheckMs = now + 1000;
        ExpireBoosts(now);
        foreach (var session in _sessionsByShip.Values) FillUp(session, now);
    }

    /// <summary>A ship that just reached a station takes the ammunition it wants from the pilot's inventory there (<see cref="AmmoRules.Refill"/>).</summary>
    private void FillUp(Session session, long now)
    {
        if (session.Ship is not { IsDead: false } || session.Host is null) return;
        Locate(session, now);
        var station = session.Hangar.Station;
        if (station == session.StationBefore) return;
        session.StationBefore = station;
        var loaded = AmmoRules.Refill(session.Hangar);
        if (loaded.Count == 0) return;
        session.HangarDirty = true;
        Enqueue(session, new HangarPacket(HangarError.None, session.Hangar));
        Enqueue(session, new NoticePacket("Depoya yüklendi: " + string.Join(", ", loaded.Select(one => $"{one.Value:N0} {AmmoCatalog.Get(one.Key).Name}")) + "."));
    }

    /// <summary>
    /// Ends the shield and speed boosts whose real time is up (they run out whether the pilot plays or
    /// not); one that ends changes the ship's values.
    /// </summary>
    private void ExpireBoosts(long now)
    {
        foreach (var session in _sessionsByShip.Values)
        {
            var hangar = session.Hangar;
            if (hangar.BoostEndsMs.Count == 0 || !HangarRules.ExpireBoosts(hangar)) continue;
            if (session.Ship is { } ship && session.Host is { } host) host.Map.ApplyLoadout(ship, now);
            session.HangarDirty = true;
            Enqueue(session, new MaterialsPacket(hangar));
        }
    }

    /// <summary>The pilot was destroyed and lost its ship and all on it: it sees the new hangar, saved at once.</summary>
    internal void OnShipLost(ShipEntity ship, HangarResult result)
    {
        if (SessionOf(ship) is not { } owner) return;
        var (lost, insured) = (result.Reference, -result.Spent);
        Log.Info($"'{owner.PlayerName}' lost its ship ({lost}); the insurance paid {insured.Credits} credits, {insured.Eter} Eter.");
        owner.UnsavedLedger.Add(new LedgerEntry(PilotTransactionKinds.ShipLost, insured,
            Cut(lost)));
        owner.HangarDirty = true;
        Enqueue(owner, new HangarPacket(HangarError.None, owner.Hangar));
        Save(owner, NowMs);
    }

    /// <summary>The player's pet was destroyed: its hangar (the pet no longer out) goes to the client.</summary>
    internal void OnPetLost(ShipEntity ship)
    {
        if (SessionOf(ship) is not { } owner) return;
        owner.HangarDirty = true;
        Enqueue(owner, new HangarPacket(HangarError.None, owner.Hangar));
    }

    internal void OnAmmoChanged(ShipEntity ship, AmmoType type)
    {
        if (SessionOf(ship) is not { } owner) return;
        owner.HangarDirty = true;
        var hangar = owner.Hangar;
        Enqueue(owner, new AmmoPacket(hangar.SelectedAmmo, type, hangar.AmmoCount(type), hangar.SelectedRocket));
    }

    // ---- Sending ----

    /// <summary>
    /// Sends at once. A reliable packet first flushes the session's pending batch, so the client still gets
    /// everything in the order it happened.
    /// </summary>
    internal void Send<T>(Session session, in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered)
        where T : IPacket
    {
        if (method == DeliveryMethod.ReliableOrdered) Flush(session);
        session.Peer.Send(PacketIO.Write(_writer, packet), method);
        _pendingSend = true;
    }

    /// <summary>Queues a packet about <paramref name="subject"/> for every client that sees it.</summary>
    internal void SendToObservers<T>(ShipEntity subject, in T packet, Session? except = null) where T : IPacket
    {
        if (subject.Observers.Count == 0) return;
        PacketIO.Write(_writer, packet); // encoded once, copied into each batch
        foreach (var observer in subject.Observers)
            if (observer != except) Enqueue((Session)observer, _writer);
    }

    /// <summary>
    /// Like the other <see cref="SendToObservers{T}(ShipEntity, in T, Session?)"/>, but the pilots of
    /// <paramref name="shipA"/> and <paramref name="shipB"/> and those locked onto <paramref name="lockedOn"/> get
    /// <paramref name="packet"/>, everyone else <paramref name="others"/> (each encoded once).
    /// </summary>
    internal void SendToObservers<T>(ShipEntity subject, in T packet, in T others, int shipA, int shipB, int lockedOn)
        where T : IPacket
    {
        if (subject.Observers.Count == 0) return;
        PacketIO.Write(_writer, packet);
        PacketIO.Write(_otherWriter, others);
        foreach (var observer in subject.Observers)
        {
            var session = (Session)observer;
            var involved = session.Ship is { } own && (own.Id == shipA || own.Id == shipB || own.TargetId == lockedOn);
            Enqueue(session, involved ? _writer : _otherWriter);
        }
    }

    /// <summary>Queues a packet for the session's next batch.</summary>
    internal void Enqueue<T>(Session session, in T packet) where T : IPacket =>
        Enqueue(session, PacketIO.Write(_writer, packet));

    private void Enqueue(Session session, NetDataWriter written)
    {
        if (session.Outbox.Length + written.Length > MaxBatchBytes) Flush(session);
        PacketBatch.AppendWritten(session.Outbox, written);
    }

    private void Flush(Session session)
    {
        if (!session.HasPending) return;
        session.Peer.Send(session.Outbox, DeliveryMethod.ReliableOrdered);
        PacketBatch.Begin(session.Outbox);
        _pendingSend = true;
    }

    private void FlushAll()
    {
        foreach (var session in Players) Flush(session);
    }

    private void ReportStats(long nowMs)
    {
        if (!_stats.IsDue(nowMs)) return;
        var online = _sessionsByShip.Count;
        var visible = 0L;
        foreach (var session in _sessionsByShip.Values) visible += session.Visible.Count;
        var ships = 0;
        var viewChanges = 0L;
        foreach (var host in _maps.Values)
        {
            ships += host.Map.Ships.Count;
            viewChanges += host.Interest.ViewChanges;
            host.Interest.ViewChanges = 0;
        }
        var statistics = _net.Statistics;
        var report = _stats.TryReport(nowMs, online, ships, online == 0 ? 0 : (double)visible / online,
            viewChanges, _store.Pending, statistics.BytesSent, statistics.BytesReceived);
        if (report is not null) Log.Info(report);
    }

    /// <summary>
    /// Disconnects the client. The <see cref="ErrorPacket"/> rides inside the disconnect packet itself
    /// (the client reads it from <c>DisconnectInfo.AdditionalData</c>), because packets still queued
    /// when a peer is disconnected are dropped.
    /// </summary>
    private void Kick(Session session, ErrorCode code, string message)
    {
        Log.Warn($"Kicking peer {session.Peer.Id}: {code} ({message})");
        EndSession(session);
        _net.DisconnectPeer(session.Peer, PacketIO.Write(_writer, new ErrorPacket(code, message)));
    }
}
