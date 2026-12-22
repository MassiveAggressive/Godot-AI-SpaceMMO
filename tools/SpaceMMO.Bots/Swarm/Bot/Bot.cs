using System.Net;
using System.Numerics;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Bots;

/// <summary>
/// One fake player for load tests: its own connection, speaking the real protocol. Wanderers fly to random points
/// across the map; hunters lock onto nearby weak NPCs and fight them, so combat traffic is part of the load.
/// <para>
/// The connection runs in LiteNetLib's manual mode (no threads of its own): <see cref="BotSwarm"/> drives
/// hundreds of bots from one thread through <see cref="Update"/>.
/// </para>
/// </summary>
public sealed class Bot
{
    public enum State { Connecting, InGame, Disconnected }

    private const double ThinkIntervalMs = 500;
    private const double TimeSyncIntervalMs = 2000;
    private const float HuntRadius = 400f;
    private const float ApproachAbove = 0.85f;
    private const float ApproachTo = 0.6f;

    private readonly string _ticket;
    private readonly bool _hunter;
    private MapDefinition _map = MapCatalog.Default;
    private readonly Random _random;
    private readonly NetManager _net;
    private readonly NetDataWriter _writer = new();
    private readonly Dictionary<int, BotContact> _contacts = new();
    private readonly float _laserRange = ShipCatalog.Get(ShipType.Starter).LaserRange;
    private NetPeer? _server;
    private double _serverClockOffsetMs;
    private double _nextThinkMs;
    private double _nextWanderMs;
    private double _nextTimeSyncMs;
    private int _targetId;
    private bool _attacking;

    public Bot(string ticket, bool hunter, int seed)
    {
        _ticket = ticket;
        _hunter = hunter;
        _random = new Random(seed);

        var listener = new EventBasedNetListener();
        listener.PeerConnectedEvent += OnConnected;
        listener.PeerDisconnectedEvent += OnDisconnected;
        listener.NetworkReceiveEvent += OnReceive;
        _net = new NetManager(listener) { AutoRecycle = true, IPv6Enabled = false, EnableStatistics = true };
    }

    public State CurrentState { get; private set; } = State.Connecting;
    public bool IsDead { get; private set; }
    public int PlayerId { get; private set; }
    public int Kills { get; private set; }
    public int Visible => _contacts.Count;
    public long BytesReceived => _net.Statistics.BytesReceived;
    public string? DisconnectReason { get; private set; }

    public void Connect(string host, int port, double nowMs)
    {
        _net.Start(IPAddress.Any, IPAddress.IPv6Any, 0, manualMode: true);
        _server = _net.Connect(host, port, NetConfig.ConnectionKey);
        _nextThinkMs = nowMs + _random.NextDouble() * ThinkIntervalMs; // spread the bots' thinking over time
    }

    public void Stop() => _net.Stop();

    /// <summary>Receives, decides, sends. <paramref name="elapsedMs"/> is the time since the previous call.</summary>
    public void Update(double nowMs, float elapsedMs)
    {
        _net.PollEvents();

        if (CurrentState == State.InGame)
        {
            if (nowMs >= _nextTimeSyncMs)
            {
                _nextTimeSyncMs = nowMs + TimeSyncIntervalMs;
                Send(new TimeSyncRequestPacket(nowMs), DeliveryMethod.Unreliable);
            }
            if (nowMs >= _nextThinkMs)
            {
                _nextThinkMs = nowMs + ThinkIntervalMs;
                if (!IsDead) Think(nowMs);
            }
        }

        _net.ManualUpdate(elapsedMs);
    }

    // ---- Behaviour ----

    private void Think(double nowMs)
    {
        if (!_contacts.TryGetValue(PlayerId, out var me)) return;
        var serverNow = nowMs + _serverClockOffsetMs;
        var position = me.Move.PositionAt(serverNow);

        if (_hunter && Hunt(position, serverNow)) return;

        if (nowMs < _nextWanderMs) return;
        _nextWanderMs = nowMs + 4000 + _random.NextDouble() * 6000;
        MoveTo(new Vector2((float)_random.NextDouble() * _map.Width,
                           (float)_random.NextDouble() * _map.Height));
    }

    /// <summary>Chases and fights a Ikarus. Returns false when there is nothing to hunt.</summary>
    private bool Hunt(Vector2 position, double serverNow)
    {
        if (_targetId == 0 || !_contacts.ContainsKey(_targetId))
        {
            _targetId = 0;
            var prey = Nearest(position, serverNow);
            if (prey is null) return false;
            _targetId = prey.Id;
            _attacking = false;
            Send(new SelectTargetPacket(prey.Id));
        }

        var target = _contacts[_targetId].Move.PositionAt(serverNow);
        var offset = target - position;
        var distance = offset.Length();
        if (distance > _laserRange * ApproachAbove)
            MoveTo(target - offset / distance * _laserRange * ApproachTo);
        if (!_attacking)
        {
            _attacking = true;
            Send(new AttackPacket(true));
        }
        return true;
    }

    private BotContact? Nearest(Vector2 position, double serverNow)
    {
        BotContact? best = null;
        var bestDistance = HuntRadius;
        foreach (var contact in _contacts.Values)
        {
            if (contact.Kind != EntityKind.Npc || contact.Type != ShipType.Ikarus) continue;
            var distance = Vector2.Distance(position, contact.Move.PositionAt(serverNow));
            if (distance >= bestDistance) continue;
            best = contact;
            bestDistance = distance;
        }
        return best;
    }

    private void MoveTo(Vector2 target)
    {
        target = _map.Clamp(target);
        Send(new MoveToPacket(target.X, target.Y));
    }

    private void Send<T>(in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered) where T : IPacket =>
        _server?.Send(PacketIO.Write(_writer, packet), method);

    // ---- Network events ----

    private void OnConnected(NetPeer peer) => Send(new HelloPacket(NetConfig.ProtocolVersion, _ticket));

    private void OnDisconnected(NetPeer peer, DisconnectInfo info)
    {
        CurrentState = State.Disconnected;
        DisconnectReason = info.Reason.ToString();
        if (info.AdditionalData.AvailableBytes > 0 && PacketIO.TryReadType(info.AdditionalData, out var type)
                                                   && type == PacketType.Error)
        {
            var error = ErrorPacket.Read(info.AdditionalData);
            DisconnectReason = $"{error.Code}: {error.Message}";
        }
    }

    private void OnReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        if (!PacketIO.TryReadType(reader, out var type)) return;
        if (type != PacketType.Batch)
        {
            Handle(reader, type);
            return;
        }
        while (reader.AvailableBytes > 0 && PacketIO.TryReadType(reader, out type))
            if (!Handle(reader, type)) return;
    }

    private bool Handle(NetDataReader reader, PacketType type)
    {
        switch (type)
        {
            case PacketType.Welcome:
                var welcome = WelcomePacket.Read(reader);
                PlayerId = welcome.PlayerEntityId;
                _map = MapCatalog.Get(welcome.MapId);
                _serverClockOffsetMs = welcome.ServerTimeMs - BotSwarm.NowMs;
                CurrentState = State.InGame;
                break;
            case PacketType.EntitySpawn:
                var spawn = EntitySpawnPacket.Read(reader);
                _contacts[spawn.EntityId] = new BotContact(spawn.EntityId, spawn.Kind, spawn.ShipType, spawn.Move);
                if (spawn.EntityId == PlayerId) IsDead = false;
                break;
            case PacketType.EntityMove:
                var move = EntityMovePacket.Read(reader);
                if (_contacts.TryGetValue(move.EntityId, out var moved)) moved.Move = move.Move;
                break;
            case PacketType.EntityDespawn:
                _contacts.Remove(EntityDespawnPacket.Read(reader).EntityId);
                break;
            case PacketType.Death:
                var death = DeathPacket.Read(reader);
                _contacts.Remove(death.EntityId);
                if (death.EntityId == PlayerId)
                {
                    IsDead = true;
                    _targetId = 0;
                    _attacking = false;
                }
                break;
            case PacketType.CombatState:
                var state = CombatStatePacket.Read(reader);
                _targetId = state.TargetId;
                _attacking = state.Attacking;
                break;
            case PacketType.Reward:
                RewardPacket.Read(reader);
                Kills++;
                break;
            case PacketType.Shot:
                ShotPacket.Read(reader);
                break;
            case PacketType.Rocket:
                RocketPacket.Read(reader);
                break;
            case PacketType.RocketHit:
                RocketHitPacket.Read(reader);
                break;
            case PacketType.Health:
                HealthPacket.Read(reader);
                break;
            case PacketType.TimeSyncResponse:
                TimeSyncResponsePacket.Read(reader);
                break;
            case PacketType.Hangar:
                HangarPacket.Read(reader);
                break;
            case PacketType.Ammo:
                AmmoPacket.Read(reader);
                break;
            case PacketType.ShipChanged:
                ShipChangedPacket.Read(reader);
                break;
            case PacketType.Notice:
                NoticePacket.Read(reader);
                break;
            case PacketType.Transfer:
                TransferPacket.Read(reader); // bots never jump
                break;
            case PacketType.ChatMessage:
                ChatMessagePacket.Read(reader);
                break;
            case PacketType.SocialState:
                SocialStatePacket.Read(reader);
                break;
            case PacketType.Invite:
                InvitePacket.Read(reader); // bots ignore invitations (they expire)
                break;
            case PacketType.PilotTag:
                PilotTagPacket.Read(reader);
                break;
            default:
                return false; // unknown: the rest of a batch cannot be read
        }
        return true;
    }
}
