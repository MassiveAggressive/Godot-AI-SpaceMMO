using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Finds hitches (debug, <c>--frame-probe=seconds</c>): records every frame of the running game (its length, the time
/// scripts took, garbage collections, how far the drawn clock is from the server's, how evenly the player's ship
/// moved) and prints the long ones and how often they come (<c>[FrameProbe]</c> lines). With
/// <c>--frame-probe-file=path</c> every frame goes into a CSV file too. It starts a few seconds after joining.
/// </summary>
[GlobalClass]
public partial class FrameProbe : Node
{
    private const double WarmUpSeconds = 5;

    public EntityManager Entities { get; set; } = null!;
    public double Seconds { get; set; } = 30;

    private readonly record struct Frame(double At, double Ms, double ScriptMs, int Gc0, int Gc1, int Gc2, double ClockErrorMs, double Speed, double DeltaMs, double DrawMs);

    private readonly List<Frame> _frames = new(400000);
    private double _lastMs = -1;
    private double _startMs = -1;
    private System.Numerics.Vector2? _lastPosition;

    private double _processFromMs;
    private double _drawFromMs;
    /// <summary>How long drawing the last frame took on this thread, waiting for the screen included.</summary>
    private double _drawMs;

    public override void _Ready()
    {
        ProcessPriority = 1000; // after the ships and the camera
        GetTree().ProcessFrame += OnProcessFrame;
        RenderingServer.FramePreDraw += OnPreDraw;
        RenderingServer.FramePostDraw += OnPostDraw;
    }

    public override void _ExitTree()
    {
        GetTree().ProcessFrame -= OnProcessFrame;
        RenderingServer.FramePreDraw -= OnPreDraw;
        RenderingServer.FramePostDraw -= OnPostDraw;
    }

    private void OnProcessFrame() => _processFromMs = NetworkClient.LocalNowMs;
    private void OnPreDraw() => _drawFromMs = NetworkClient.LocalNowMs;
    private void OnPostDraw() => _drawMs = NetworkClient.LocalNowMs - _drawFromMs;

    public override void _Process(double delta)
    {
        if (Entities.PlayerShip is not { } ship) return;
        var now = NetworkClient.LocalNowMs;
        if (_startMs < 0) _startMs = now + WarmUpSeconds * 1000;
        var position = ship.GamePosition;
        if (_lastMs >= 0 && now >= _startMs)
        {
            var net = NetworkClient.Instance;
            var moved = _lastPosition is { } last ? System.Numerics.Vector2.Distance(last, position) : 0f;
            _frames.Add(new Frame((now - _startMs) / 1000, now - _lastMs, now - _processFromMs,
                GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), net.FrameServerMs - net.ServerNowMs,
                delta > 0 ? moved / delta : 0, delta * 1000, _drawMs));
        }
        _lastMs = now;
        _lastPosition = position;
        if (now < _startMs + Seconds * 1000) return;
        Report();
        QueueFree();
    }

    private void Report()
    {
        var lengths = _frames.Select(frame => frame.Ms).OrderBy(ms => ms).ToList();
        if (lengths.Count == 0) return;
        double At(double share) => lengths[(int)(share * (lengths.Count - 1))];
        var median = At(0.5);
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"[FrameProbe] {_frames.Count} frames in {Seconds:0} s: median {median:0.00} ms, 99% {At(0.99):0.00}, 99.9% {At(0.999):0.00}, longest {lengths[^1]:0.00}; " +
            $"GC {_frames[^1].Gc0 - _frames[0].Gc0}/{_frames[^1].Gc1 - _frames[0].Gc1}/{_frames[^1].Gc2 - _frames[0].Gc2}"));
        for (var i = 1; i < _frames.Count; i++)
        {
            var frame = _frames[i];
            if (frame.Ms < Math.Max(median * 1.8, median + 4)) continue;
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"[FrameProbe] hitch at {frame.At:0.000} s: {frame.Ms:0.0} ms (scripts {frame.ScriptMs:0.0} ms, drawing the one before {frame.DrawMs:0.0} ms), collections +{frame.Gc0 - _frames[i - 1].Gc0}/{frame.Gc1 - _frames[i - 1].Gc1}/{frame.Gc2 - _frames[i - 1].Gc2}, clock error {frame.ClockErrorMs:0.0} ms, speed {frame.Speed:0.0}"));
        }
        if (CommandLine.Value("frame-probe-file") is not { } path) return;
        File.WriteAllLines(path, _frames.Select(f => string.Create(CultureInfo.InvariantCulture,
            $"{f.At:0.0000},{f.Ms:0.000},{f.ScriptMs:0.000},{f.Gc0},{f.Gc1},{f.Gc2},{f.ClockErrorMs:0.000},{f.Speed:0.000},{f.DeltaMs:0.000},{f.DrawMs:0.000}")).Prepend("at,ms,script,gc0,gc1,gc2,clock,speed,delta,draw"));
    }
}
