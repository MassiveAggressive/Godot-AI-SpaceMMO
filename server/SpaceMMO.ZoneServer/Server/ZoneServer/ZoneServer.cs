using System.Diagnostics;
using System.Numerics;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Data;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// Real-time server for the map it hosts. Everything (network events and simulation) runs on the thread
/// that calls <see cref="Run"/>, so game code needs no locks. Packets are handled as soon as they arrive
/// (the loop wakes about every millisecond); the simulation steps at the fixed tick rate.
/// <para>
/// Commands go to the <see cref="Map"/>; what changes comes back through <see cref="IMapEvents"/> and is sent to
/// the clients that can see it, as decided by the <see cref="InterestManager"/>.
/// </para>
/// <para>
/// Packets about the world are collected per client and go out once per tick as one <see cref="PacketBatch"/>.
/// Answers to the client's own commands (its own course, combat state, time sync) go out at once; its pending
/// batch is sent first so that order is kept.
/// </para>
/// <para>
/// Players join with a game ticket from the account API, checked here by its signature. Pilots are loaded and
/// saved by the <see cref="PilotStore"/> on its own thread; progress is saved every half minute, on logout and on
/// shutdown. While a pilot is online this server is the only one writing its progress.
/// </para>
/// <para>
/// The shop and hangar are commands to this server too (<see cref="HangarActionPacket"/>), checked by the shared
/// <see cref="HangarRules"/> and allowed only at the station. A purchase is saved right away, with a ledger line.
/// </para>
/// </summary>
public sealed class ZoneServer : IMapEvents, IInterestEvents
{
    /// <summary>Move commands closer together than this are ignored (a held mouse button sends ~10 per second).</summary>
    private const long MinMoveCommandIntervalMs = 50;

    /// <summary>A batch is sent early when it would grow past this, keeping messages within one UDP datagram.</summary>
    private const int MaxBatchBytes = 1100;

    /// <summary>Progress is saved this often (each player on its own schedule) besides logout.</summary>
    private const long SaveIntervalMs = 30_000;

    /// <summary>Hangar actions closer together than this are ignored (each one is saved).</summary>
    private const long MinHangarActionIntervalMs = 100;

    /// <summary>Most credits one development grant gives.</summary>
    private const int MaxDevGrant = 1_000_000;

    private readonly int _port;
    private readonly int _maxPlayers;
    private readonly bool _devMode;
    private readonly NetManager _net;
    private readonly NetDataWriter _writer = new();
    private readonly Dictionary<int, Session> _sessions = new();          // by peer id
    private readonly Dictionary<int, Session> _sessionsByShip = new();    // by entity id of the player's ship
    private readonly Dictionary<long, Session> _sessionsByPilot = new();  // loading or playing, by pilot id
    private readonly Dictionary<string, long> _usedTickets = new();       // ticket id -> server time it expires
    private readonly GameTokens _tokens;
    private readonly PilotStore _store;
    private long _nextTicketPruneMs;
    private readonly Map _map;
    private readonly InterestManager _interest;
    private readonly ServerStats _stats = new();
    private readonly Stopwatch _clock = new();
    private bool _pendingSend;

    public long Tick { get; private set; }

    /// <summary>Server time in milliseconds since start. This is the clock clients synchronize to.</summary>
    private long NowMs => _clock.ElapsedMilliseconds;

    /// <param name="devMode">Development server: accepts <see cref="HangarActionType.DevGrantCredits"/>.</param>
    public ZoneServer(int port, int maxPlayers, bool devMode = false)
    {
        _port = port;
        _maxPlayers = maxPlayers;
        _devMode = devMode;
        _map = new Map(this, spawners: MapLayout.DefaultSpawners) { StationSafeZone = true };
        _interest = new InterestManager(this, _map.Find);
        _tokens = new GameTokens(ServerConfig.SigningKey());
        _store = new PilotStore(ServerConfig.ConnectionString());

        var listener = new EventBasedNetListener();
        listener.ConnectionRequestEvent += OnConnectionRequest;
        listener.PeerConnectedEvent += OnPeerConnected;
        listener.PeerDisconnectedEvent += OnPeerDisconnected;
        listener.NetworkReceiveEvent += OnNetworkReceive;

        _net = new NetManager(listener) { AutoRecycle = true, EnableStatistics = true };
    }

    /// <summary>Runs the server loop until <paramref name="stop"/> is cancelled.</summary>
    public void Run(CancellationToken stop)
    {
        if (!_net.Start(_port))
            throw new InvalidOperationException($"Could not open UDP port {_port}.");
        Log.Info($"Zone server listening on UDP {_port}, {NetConfig.TickRate} Hz, max {_maxPlayers} players" +
                 (_devMode ? ", development mode." : "."));

        using var timerResolution = new TimerResolution();
        var tickLength = TimeSpan.FromSeconds(1.0 / NetConfig.TickRate);
        _clock.Start();
        var nextTick = _clock.Elapsed;

        while (!stop.IsCancellationRequested)
        {
            // Handle packets right away instead of once per tick: a command or time sync would otherwise wait
            // up to a whole tick (50 ms) before the server even reads it.
            _net.PollEvents();
            _store.RunCompletions(); // pilots loaded meanwhile join the map now

            if (_clock.Elapsed >= nextTick)
            {
                var t0 = _clock.Elapsed;
                var now = NowMs;
                _map.Update(now);
                var t1 = _clock.Elapsed;
                _interest.Update(_map.Ships, now);
                var t2 = _clock.Elapsed;
                FlushAll();
                var t3 = _clock.Elapsed;
                _stats.AddTick((t1 - t0).TotalMilliseconds, (t2 - t1).TotalMilliseconds, (t3 - t2).TotalMilliseconds);
                SaveDue(now);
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

        // Save everyone before going: the database is the only thing that outlives this process.
        foreach (var session in _sessionsByShip.Values) Save(session, NowMs);
        Log.Info($"Saving {_store.Pending} pilot(s)...");
        if (!_store.Drain(TimeSpan.FromSeconds(15))) Log.Error("Saving did not finish in time; recent progress may be lost.");
        _net.Stop();
        Log.Info("Zone server stopped.");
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
        if (!_sessions.TryGetValue(peer.Id, out var session))
            return; // already ended (kicked)
        EndSession(session);
        Log.Info($"Peer {peer.Id} ({session.PlayerName ?? "not accepted"}) disconnected: {info.Reason}. " +
                 $"Online: {_sessionsByShip.Count}.");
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

        if (session.Ship is not { } ship) return;
        Save(session, NowMs);
        _sessionsByShip.Remove(ship.Id);
        _interest.RemoveObserver(session);
        _map.RemovePlayerShip(ship);
        session.Ship = null;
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
                if (!session.IsLoading) Kick(session, ErrorCode.BadPacket, "Önce giriş paketi bekleniyordu.");
                return; // loading: ignore, the client will resend once it is in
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
                    _map.SelectTarget(session.Ship!, SelectTargetPacket.Read(reader).TargetId, NowMs);
                    break;
                case PacketType.Attack:
                    _map.SetAttacking(session.Ship!, AttackPacket.Read(reader).Enabled, NowMs);
                    break;
                case PacketType.HangarAction:
                    HandleHangarAction(session, HangarActionPacket.Read(reader));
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

    // ---- Commands ----

    private void HandleHello(Session session, HelloPacket hello)
    {
        if (session.IsAccepted || session.IsLoading)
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
        session.PlayerName = ticket.PilotName;
        session.IsLoading = true;
        _sessionsByPilot[ticket.PilotId] = session;
        _store.Load(ticket.PilotId, result => OnPilotLoaded(session, result));
    }

    /// <summary>The database answered (game thread): put the pilot on the map.</summary>
    private void OnPilotLoaded(Session session, PilotLoadResult result)
    {
        if (!session.IsLoading || !_sessions.TryGetValue(session.Peer.Id, out var current) || current != session)
            return; // left (or was replaced) while loading
        session.IsLoading = false;

        if (result.Pilot is not { } pilot)
        {
            if (result.Failed) Kick(session, ErrorCode.ServerError, "Pilotun yüklenemedi. Biraz sonra yeniden dene.");
            else Kick(session, ErrorCode.InvalidTicket, "Pilot bulunamadı.");
            return;
        }

        var now = NowMs;
        Vector2? position = pilot.Position is { } saved && float.IsFinite(saved.X) && float.IsFinite(saved.Y)
            ? WorldConfig.ClampToMap(saved)
            : null;

        // Spawning announces the ship to the players around it; this session gets its own view after Welcome,
        // which must come first (all reliable-ordered).
        var ship = _map.SpawnPlayerShip(pilot.Name, now, position, pilot.Hangar);
        session.PlayerName = pilot.Name;
        session.Faction = pilot.Faction;
        session.Ship = ship;
        session.Xp = session.SavedXp = pilot.Xp;
        session.Hangar = pilot.Hangar;
        session.SavedCredits = pilot.Hangar.Credits;
        session.SavedPosition = ship.PositionAt(now);
        session.NextSaveMs = now + SaveIntervalMs;
        _sessionsByShip[ship.Id] = session;

        Send(session, new WelcomePacket(ship.Id, NetConfig.TickRate, now, pilot.Name, pilot.Faction, session.Xp,
            session.Credits));
        Send(session, new HangarPacket(HangarError.None, session.Hangar));
        _interest.AddObserver(session, now); // queues a spawn for everything in view, its own ship included
        Flush(session);

        Log.Info($"Peer {session.Peer.Id} joined as '{pilot.Name}' (pilot {pilot.Id}, entity {ship.Id}). " +
                 $"Online: {_sessionsByShip.Count}.");
    }

    private void PruneUsedTickets(long now)
    {
        if (now < _nextTicketPruneMs) return;
        _nextTicketPruneMs = now + 10_000;
        foreach (var (id, expires) in _usedTickets)
            if (expires < now) _usedTickets.Remove(id);
    }

    // ---- Saving ----

    /// <summary>Queues a save for players whose turn has come (each every <see cref="SaveIntervalMs"/>).</summary>
    private void SaveDue(long now)
    {
        foreach (var session in _sessionsByShip.Values)
        {
            if (now < session.NextSaveMs) continue;
            session.NextSaveMs = now + SaveIntervalMs;
            Save(session, now, onlyIfChanged: true);
        }
    }

    private void Save(Session session, long now, bool onlyIfChanged = false)
    {
        if (session.Ship is not { } ship || session.PilotId == 0) return;
        var position = ship.PositionAt(now);
        if (onlyIfChanged && session.Xp == session.SavedXp && session.Credits == session.SavedCredits
            && !session.HangarDirty && session.UnsavedLedger.Count == 0
            && Vector2.Distance(position, session.SavedPosition) < 1f)
            return;

        var ledger = new List<CreditEntry>(session.UnsavedLedger);
        if (session.UnsavedCredits != 0)
            ledger.Add(new CreditEntry(CreditTransactionKinds.NpcRewards, session.UnsavedCredits,
                $"{session.UnsavedKills} kills"));
        _store.Save(new PilotSnapshot(session.PilotId, session.Xp, session.Credits, position,
            HangarJson.Write(session.Hangar), ledger));
        session.SavedXp = session.Xp;
        session.SavedCredits = session.Credits;
        session.SavedPosition = position;
        session.UnsavedCredits = 0;
        session.UnsavedKills = 0;
        session.UnsavedLedger.Clear();
        session.HangarDirty = false;
    }

    // ---- Hangar ----

    /// <summary>
    /// A shop, hangar or ammunition command. Everything but choosing ammunition needs the ship at the station.
    /// The client always gets the resulting hangar back, with the error if the action was refused.
    /// </summary>
    private void HandleHangarAction(Session session, HangarActionPacket action)
    {
        var now = NowMs;
        if (now - session.LastHangarActionMs < MinHangarActionIntervalMs) return; // too frequent: drop
        session.LastHangarActionMs = now;

        var ship = session.Ship!;
        var hangar = session.Hangar;
        HangarResult result;
        if (action.Action == HangarActionType.SelectAmmo)
            result = HangarRules.SelectAmmo(hangar, (AmmoType)action.Arg);
        else if (action.Action == HangarActionType.DevGrantCredits)
            result = DevGrant(session, action.Arg);
        else if (ship.IsDead)
            result = HangarError.ShipDestroyed;
        else if (!WorldConfig.IsAtStation(ship.PositionAt(now)))
            result = HangarError.NotDocked;
        else
            result = action.Action switch
            {
                HangarActionType.BuyShip => HangarRules.BuyShip(hangar, (ShipType)action.Arg),
                HangarActionType.ActivateShip => HangarRules.ActivateShip(hangar, (ShipType)action.Arg),
                HangarActionType.BuyItem => HangarRules.BuyItem(hangar, (ItemType)action.Arg),
                HangarActionType.Equip => HangarRules.Equip(hangar, action.Arg),
                HangarActionType.Unequip => HangarRules.Unequip(hangar, action.Arg),
                HangarActionType.Upgrade => HangarRules.Upgrade(hangar, action.Arg),
                HangarActionType.BuyAmmo => HangarRules.BuyAmmo(hangar, (AmmoType)action.Arg, action.Count),
                _ => HangarError.UnknownItem,
            };

        if (result.Ok)
        {
            session.HangarDirty = true;
            if (result.CreditsSpent != 0)
                session.UnsavedLedger.Add(new CreditEntry(CreditTransactionKinds.Purchase, -result.CreditsSpent,
                    result.Reference));
            if (result.LoadoutChanged) _map.ApplyLoadout(ship, now);
            if (action.Action != HangarActionType.SelectAmmo) Save(session, now); // purchases are kept at once
        }
        Send(session, new HangarPacket(result.Error, hangar));
    }

    private HangarResult DevGrant(Session session, int credits)
    {
        if (!_devMode) return HangarError.NotAllowed;
        if (credits < 1 || credits > MaxDevGrant) return HangarError.InvalidCount;
        session.Hangar.Credits += credits;
        session.UnsavedLedger.Add(new CreditEntry(CreditTransactionKinds.DevGrant, credits, "dev"));
        Log.Info($"Development grant: '{session.PlayerName}' +{credits} credits.");
        return HangarError.None;
    }

    private void HandleMoveTo(Session session, MoveToPacket move)
    {
        if (!float.IsFinite(move.X) || !float.IsFinite(move.Y))
        {
            Kick(session, ErrorCode.BadPacket, "Geçersiz hareket hedefi.");
            return;
        }

        var now = NowMs;
        if (now - session.LastMoveCommandMs < MinMoveCommandIntervalMs)
            return; // too frequent: drop silently, the next one will get through
        session.LastMoveCommandMs = now;

        _map.MoveTo(session.Ship!, new Vector2(move.X, move.Y), now);
    }

    // ---- Map events -> packets ----

    void IMapEvents.ShipSpawned(ShipEntity ship) => _interest.ShipAppeared(ship, NowMs);

    void IMapEvents.ShipMoved(ShipEntity ship)
    {
        // The owner gets its own new course at once (it confirms the client's prediction); the rest at tick end.
        var owner = _sessionsByShip.GetValueOrDefault(ship.Id);
        SendToObservers(ship, new EntityMovePacket(ship.Id, ship.Move), except: owner);
        if (owner is not null && owner.Visible.Contains(ship))
            Send(owner, new EntityMovePacket(ship.Id, ship.Move));
    }

    void IMapEvents.ShotFired(ShipEntity attacker, ShipEntity target, int damage, bool hit) =>
        SendToObservers(attacker, new ShotPacket(attacker.Id, target.Id, damage, hit));

    void IMapEvents.HealthChanged(ShipEntity ship) =>
        SendToObservers(ship, new HealthPacket(ship.Id, ship.Hull, ship.Shield));

    void IMapEvents.ShipDied(ShipEntity ship, ShipEntity? killer)
    {
        SendToObservers(ship, new DeathPacket(ship.Id, killer?.Id ?? 0));
        _interest.ShipGone(ship);
        if (ship.IsPlayer)
            Log.Info($"'{ship.Name}' was destroyed by '{killer?.Name ?? "?"}'.");
    }

    void IMapEvents.ShipRemoved(ShipEntity ship)
    {
        SendToObservers(ship, new EntityDespawnPacket(ship.Id));
        _interest.ShipGone(ship);
    }

    void IMapEvents.CombatStateChanged(ShipEntity ship)
    {
        if (_sessionsByShip.TryGetValue(ship.Id, out var owner))
            Send(owner, new CombatStatePacket(ship.TargetId, ship.Attacking));
    }

    void IMapEvents.Rewarded(ShipEntity player, int xp, int credits)
    {
        if (!_sessionsByShip.TryGetValue(player.Id, out var owner)) return;
        owner.Xp += xp;
        owner.Hangar.Credits += credits;
        owner.UnsavedCredits += credits;
        owner.UnsavedKills++;
        Send(owner, new RewardPacket(xp, credits, owner.Xp, owner.Credits));
    }

    void IMapEvents.ShipChanged(ShipEntity ship) =>
        SendToObservers(ship, new ShipChangedPacket(ship.Id, ship.Type, ship.Stats.MaxHull, ship.Stats.MaxShield,
            ship.Hull, ship.Shield));

    void IMapEvents.AmmoChanged(ShipEntity ship)
    {
        if (!_sessionsByShip.TryGetValue(ship.Id, out var owner)) return;
        owner.HangarDirty = true;
        var hangar = owner.Hangar;
        Enqueue(owner, PacketIO.Write(_writer,
            new AmmoPacket(hangar.SelectedAmmo, hangar.SelectedAmmo, hangar.AmmoCount(hangar.SelectedAmmo))));
    }

    // ---- Visibility -> packets ----

    void IInterestEvents.Entered(Observer observer, ShipEntity ship) =>
        Enqueue((Session)observer, PacketIO.Write(_writer, ship.ToSpawnPacket()));

    void IInterestEvents.Left(Observer observer, ShipEntity ship) =>
        Enqueue((Session)observer, PacketIO.Write(_writer, new EntityDespawnPacket(ship.Id)));

    // ---- Sending ----

    /// <summary>
    /// Sends at once. A reliable packet first flushes the session's pending batch, so the client still gets
    /// everything in the order it happened.
    /// </summary>
    private void Send<T>(Session session, in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered)
        where T : IPacket
    {
        if (method == DeliveryMethod.ReliableOrdered) Flush(session);
        session.Peer.Send(PacketIO.Write(_writer, packet), method);
        _pendingSend = true;
    }

    /// <summary>Queues a packet about <paramref name="subject"/> for every client that sees it.</summary>
    private void SendToObservers<T>(ShipEntity subject, in T packet, Session? except = null) where T : IPacket
    {
        if (subject.Observers.Count == 0) return;
        PacketIO.Write(_writer, packet); // encoded once, copied into each batch
        foreach (var observer in subject.Observers)
            if (observer != except) Enqueue((Session)observer, _writer);
    }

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
        foreach (var session in _sessionsByShip.Values) Flush(session);
    }

    private void ReportStats(long nowMs)
    {
        if (!_stats.IsDue(nowMs)) return;
        var online = _sessionsByShip.Count;
        var visible = 0L;
        foreach (var session in _sessionsByShip.Values) visible += session.Visible.Count;
        var statistics = _net.Statistics;
        var report = _stats.TryReport(nowMs, online, _map.Ships.Count, online == 0 ? 0 : (double)visible / online,
            _interest.ViewChanges, _store.Pending, statistics.BytesSent, statistics.BytesReceived);
        _interest.ViewChanges = 0;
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
