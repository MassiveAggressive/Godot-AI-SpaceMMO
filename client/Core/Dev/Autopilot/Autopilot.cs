using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Test helper: with <c>--autopilot</c> on the command line, flies the player's ship to a random point near the
/// spawn every few seconds, so a second client has something to watch. Does nothing otherwise.
/// </summary>
[GlobalClass]
public partial class Autopilot : Node
{
    private const double IntervalMs = 2000;
    private const float Range = 120f;

    [Export] public EntityManager Entities { get; set; } = null!;

    private double _nextMoveLocalMs;

    public override void _Ready() => SetProcess(CommandLine.Has("autopilot"));

    public override void _Process(double delta)
    {
        var net = NetworkClient.Instance;
        if (net.CurrentState != NetworkClient.State.InGame || Entities.PlayerShip is null) return;
        if (NetworkClient.LocalNowMs < _nextMoveLocalMs) return;
        _nextMoveLocalMs = NetworkClient.LocalNowMs + IntervalMs;

        var target = WorldConfig.ClampToMap(WorldConfig.SpawnCenter +
                                            new GameVector((float)GD.RandRange(-Range, Range), (float)GD.RandRange(-Range, Range)));
        net.Send(new MoveToPacket(target.X, target.Y));
        Entities.PredictPlayerMove(target);
        GD.Print($"[Autopilot] Flying to ({target.X:F0}, {target.Y:F0})");
    }
}
