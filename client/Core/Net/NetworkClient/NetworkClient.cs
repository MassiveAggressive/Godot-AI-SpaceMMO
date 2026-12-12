using System;
using Godot;
using LiteNetLib;
using LiteNetLib.Utils;
using SpaceMMO.Shared.Net;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.Net;

/// <summary>
/// Autoload that owns the connection to the zone server. Network events are raised from <see cref="_Process"/>
/// (inside <c>PollEvents</c>), so handlers run on the main thread and may touch nodes.
/// <para>
/// Command line (after <c>--</c>): <c>--server=host:port</c>, <c>--name=PlayerName</c>.
/// </para>
/// </summary>
[GlobalClass]
public partial class NetworkClient : Node
{
    public enum State { Disconnected, Connecting, Connected, InGame }

    [Signal] public delegate void StatusChangedEventHandler(string status);
    [Signal] public delegate void WelcomedEventHandler(int playerId, string message);

    public static NetworkClient Instance { get; private set; } = null!;

    public State CurrentState { get; private set; } = State.Disconnected;
    public string Status { get; private set; } = "";
    public int PlayerId { get; private set; } = -1;

    private NetManager _net = null!;
    private NetPeer? _server;
    private readonly NetDataWriter _writer = new();
    private string _playerName = "";

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        var listener = new EventBasedNetListener();
        listener.PeerConnectedEvent += OnConnected;
        listener.PeerDisconnectedEvent += OnDisconnected;
        listener.NetworkReceiveEvent += OnReceive;
        _net = new NetManager(listener) { AutoRecycle = true };
        _net.Start();

        var (host, port, name) = ReadCommandLine();
        _playerName = name;
        Connect(host, port);
    }

    public override void _Process(double delta) => _net.PollEvents();

    public override void _ExitTree() => _net.Stop();

    public void Connect(string host, int port)
    {
        SetStatus(State.Connecting, $"Connecting to {host}:{port}...");
        _server = _net.Connect(host, port, NetConfig.ConnectionKey);
    }

    private void OnConnected(NetPeer peer)
    {
        SetStatus(State.Connected, "Connected, logging in...");
        Send(new HelloPacket(NetConfig.ProtocolVersion, _playerName));
    }

    private void OnDisconnected(NetPeer peer, DisconnectInfo info)
    {
        _server = null;
        PlayerId = -1;

        // A server kick carries an ErrorPacket as the disconnect data.
        var reason = info.Reason.ToString();
        if (info.AdditionalData.AvailableBytes > 0
            && PacketIO.TryReadType(info.AdditionalData, out var type) && type == PacketType.Error)
        {
            var error = ErrorPacket.Read(info.AdditionalData);
            reason = $"{error.Code}: {error.Message}";
        }
        SetStatus(State.Disconnected, $"Disconnected ({reason})");
    }

    private void OnReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod method)
    {
        if (!PacketIO.TryReadType(reader, out var type))
        {
            GD.PushWarning("Received an unknown packet from the server.");
            return;
        }

        switch (type)
        {
            case PacketType.Welcome:
                var welcome = WelcomePacket.Read(reader);
                PlayerId = welcome.PlayerId;
                SetStatus(State.InGame, $"{welcome.Message} (id {welcome.PlayerId}, {welcome.TickRate} Hz)");
                EmitSignal(SignalName.Welcomed, welcome.PlayerId, welcome.Message);
                break;
            default:
                GD.PushWarning($"Unhandled packet {type}.");
                break;
        }
    }

    public void Send<T>(in T packet, DeliveryMethod method = DeliveryMethod.ReliableOrdered) where T : IPacket
    {
        _server?.Send(PacketIO.Write(_writer, packet), method);
    }

    private void SetStatus(State state, string status)
    {
        CurrentState = state;
        Status = status;
        GD.Print($"[Net] {status}");
        EmitSignal(SignalName.StatusChanged, status);
    }

    private static (string host, int port, string name) ReadCommandLine()
    {
        var host = "127.0.0.1";
        var port = NetConfig.DefaultZonePort;
        var name = $"Pilot{Random.Shared.Next(1000, 10000)}";

        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--server="))
            {
                var value = arg["--server=".Length..];
                var colon = value.LastIndexOf(':');
                if (colon > 0 && int.TryParse(value[(colon + 1)..], out var p))
                {
                    host = value[..colon];
                    port = p;
                }
                else host = value;
            }
            else if (arg.StartsWith("--name="))
                name = arg["--name=".Length..];
        }
        return (host, port, name);
    }
}
