using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Offline FPS benchmark for drones (no server): fills the screen with flying ships of the real ship scene
/// (<see cref="ShipView"/>), each with ten drones, in growing stages (<see cref="Stages"/>), and measures each stage
/// with V-Sync off: average FPS, 1% low, frame time and draw calls. All ships are kept in view so every drone is
/// drawn. Results go on screen and to <c>.dev/benchmark.log</c>, which the editor's "Sunucu" panel shows.
/// Started from that panel (or <c>--path client res://Core/Dev/DroneBenchmark/DroneBenchmark.tscn</c>);
/// <c>--quit-when-done</c> closes the window at the end.
/// </summary>
[GlobalClass]
public partial class DroneBenchmark : Node3D
{
    private const double WarmupSeconds = 2;
    private const double MeasureSeconds = 6;
    /// <summary>Room per ship in the crowd, in metres (a ship with its drone formation is about 25 m across).</summary>
    private const float SpacingPerShip = 14f;
    private const float PitchDegrees = 45f;

    /// <summary>Ten drones: the count in the low bits, then one set bit per Sentinel (<c>DroneLook</c>).</summary>
    private const int TenSentinels = 10 | 0x3FF << 4;
    private const int TenSparks = 10;
    private const int FiveAndFive = 10 | 0x155 << 4;

    private static readonly Stage[] Stages =
    [
        new(50, 0, "dronsuz"),
        new(50, TenSentinels, "10 Nöbetçi"),
        new(100, 0, "dronsuz"),
        new(100, TenSentinels, "10 Nöbetçi"),
        new(150, 0, "dronsuz"),
        new(150, TenSparks, "10 Kıvılcım"),
        new(150, FiveAndFive, "5 Nöbetçi + 5 Kıvılcım"),
        new(150, TenSentinels, "10 Nöbetçi"),
        new(250, TenSentinels, "10 Nöbetçi"),
        new(400, TenSentinels, "10 Nöbetçi"),
    ];

    [Export] public PackedScene ShipScene { get; set; } = null!;
    [Export] public Camera3D Camera { get; set; } = null!;
    [Export] public Label Status { get; set; } = null!;

    private readonly List<ShipView> _ships = [];
    private readonly List<string> _results = [];
    private readonly List<double> _frameMs = [];
    private readonly RandomNumberGenerator _random = new();
    private int _stage = -1;
    private double _stageTime;
    private double _lastUsec;
    private float _area;
    private int _nextId = 1;
    private string _logPath = "";
    private bool _done;

    private readonly record struct Stage(int Ships, int Drones, string Label);

    private static double ServerNow => NetworkClient.Instance.FrameServerMs;

    public override void _Ready()
    {
        _random.Seed = 12345; // the same courses every run
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var devDir = Path.Combine(Path.GetDirectoryName(ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\'))!, ".dev");
        Directory.CreateDirectory(devDir);
        _logPath = Path.Combine(devDir, "benchmark.log");
        File.WriteAllText(_logPath, "");
        var size = GetViewport().GetVisibleRect().Size;
        Log($"[FPS testi] Başladı: {RenderingServer.GetVideoAdapterName()}, {size.X}x{size.Y}, V-Sync kapalı. " +
            $"Her aşama {WarmupSeconds} sn ısınma + {MeasureSeconds} sn ölçüm; bütün gemiler ekranda.");
        NextStage();
    }

    public override void _Process(double delta)
    {
        if (Input.IsKeyPressed(Key.Escape)) GetTree().Quit();
        if (_done) return;

        Wander();
        var now = Time.GetTicksUsec();
        if (_lastUsec > 0 && _stageTime >= WarmupSeconds) _frameMs.Add((now - _lastUsec) / 1000.0);
        _lastUsec = now;
        _stageTime += delta;

        var stage = Stages[_stage];
        Status.Text = $"FPS testi  {_stage + 1}/{Stages.Length}: {stage.Ships} gemi, {stage.Label}  " +
                      $"({(_stageTime < WarmupSeconds ? "ısınma" : "ölçülüyor")})   FPS {Engine.GetFramesPerSecond():0}\n" +
                      string.Join("\n", _results);
        if (_stageTime >= WarmupSeconds + MeasureSeconds) FinishStage();
    }

    private void NextStage()
    {
        _stage++;
        foreach (var ship in _ships) ship.QueueFree();
        _ships.Clear();
        var stage = Stages[_stage];
        _area = Mathf.Sqrt(stage.Ships) * SpacingPerShip / 2f;
        for (var i = 0; i < stage.Ships; i++) Spawn(stage.Drones);
        FitCamera();
        _frameMs.Clear();
        _stageTime = 0;
        _lastUsec = 0;
    }

    private void FinishStage()
    {
        var stage = Stages[_stage];
        var sorted = _frameMs.OrderBy(ms => ms).ToList();
        var average = _frameMs.Average();
        var worstPercent = sorted.Skip((int)(sorted.Count * 0.99)).DefaultIfEmpty(sorted[^1]).Average();
        var drawCalls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
        var objects = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame);
        var triangles = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        var drones = stage.Ships * (stage.Drones & 0xF);
        var line = $"{stage.Ships,4} gemi, {drones,5} dron ({stage.Label}): ort. {1000 / average,6:0} FPS ({average:0.00} ms), " +
                   $"%1 en kötü {1000 / worstPercent,6:0} FPS, en uzun kare {sorted[^1]:0.0} ms, " +
                   $"{drawCalls} çizim çağrısı, {objects} nesne, {triangles / 1000} bin üçgen";
        _results.Add(line);
        Log($"[FPS testi] {line}");
        if (_stage + 1 < Stages.Length)
        {
            NextStage();
            return;
        }
        _done = true;
        foreach (var ship in _ships) ship.QueueFree();
        _ships.Clear();
        Status.Text = "FPS testi bitti (Esc kapatır).\n" + string.Join("\n", _results);
        Log("[FPS testi] Bitti.");
        if (OS.GetCmdlineUserArgs().Contains("--quit-when-done")) GetTree().Quit();
    }

    private void Spawn(int drones)
    {
        var id = _nextId++;
        var from = RandomPoint();
        var spawn = new EntitySpawnPacket(id, EntityKind.PlayerShip, ShipType.Starter, $"Pilot{id}",
            new MoveState(from, RandomPoint(), 30f, (long)ServerNow), 4000, 2000, 4000, 2000, Faction.Helion,
            Drones: drones);
        var ship = ShipScene.Instantiate<ShipView>();
        AddChild(ship);
        ship.Setup(spawn, isPlayer: false);
        _ships.Add(ship);
    }

    /// <summary>A ship that reached its destination gets a new one, so the crowd keeps flying and turning.</summary>
    private void Wander()
    {
        var now = ServerNow;
        foreach (var ship in _ships)
        {
            var at = ship.GamePosition;
            if (GameVector.Distance(at, ship.Destination) > 0.5f) continue;
            ship.SetServerMove(new MoveState(at, RandomPoint(), 30f, (long)now));
        }
    }

    private GameVector RandomPoint()
    {
        var angle = _random.RandfRange(0f, Mathf.Tau);
        var distance = _area * Mathf.Sqrt(_random.Randf());
        return new GameVector(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance);
    }

    /// <summary>Looks down at the crowd from the game's far camera angle, far enough that all of it is on screen.</summary>
    private void FitCamera()
    {
        var reach = _area + 15f; // drones fly outside the ships' area
        var halfFov = Mathf.DegToRad(Camera.Fov / 2f);
        // Seen at 45° the crowd is foreshortened on screen: this leaves the far drones just inside the frame.
        var distance = reach / Mathf.Tan(halfFov) * 0.9f;
        var pitch = Mathf.DegToRad(PitchDegrees);
        Camera.Far = distance * 3f;
        Camera.Position = new Vector3(0f, Mathf.Sin(pitch), Mathf.Cos(pitch)) * distance;
        Camera.LookAt(Vector3.Zero, Vector3.Up);
    }

    private void Log(string line)
    {
        GD.Print(line);
        try
        {
            File.AppendAllText(_logPath, line + "\n");
        }
        catch (IOException)
        {
            // the panel is reading it right now; the line is still printed
        }
    }
}
