using Godot;
using SpaceMMO.Client.Net;

namespace SpaceMMO.Client.UI;

/// <summary>Connection status and ping in a corner of the HUD. Temporary until the real HUD.</summary>
[GlobalClass]
public partial class ConnectionStatus : Label
{
    private const double RefreshSeconds = 0.5;

    private double _untilRefresh;

    public override void _Process(double delta)
    {
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;

        var net = NetworkClient.Instance;
        Text = net.CurrentState == NetworkClient.State.InGame
            ? $"{net.Status}\nPing: {net.PingMs} ms   Tepki: {net.RttMs:F0} ms"
            : net.Status;
    }
}
