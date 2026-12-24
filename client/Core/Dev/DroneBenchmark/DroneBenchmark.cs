using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Movement;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;
using GameVector = System.Numerics.Vector2;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// Offline FPS benchmark for drones (no server): fills the screen with flying ships of the real ship scene
/// (<see cref="ShipView"/>), each with ten drones, in growing stages (<see cref="Stages"/>), and measures each stage
/// with V-Sync off: average FPS, 1% low, frame time, the time spent in game code (process), the renderer's CPU and
/// GPU time and draw calls. The battle stages also fire lasers and rockets between the ships (with damage numbers),
/// set off explosions and lay out loot boxes; the last
/// three compare plain space with a map's sky (<see cref="SpaceSky"/>). All ships are kept in view so every drone is drawn. Results go on screen and to <c>.dev/benchmark.log</c>, which the editor's "Sunucu" panel shows.
/// Started from that panel (or <c>--path client res://Core/Dev/DroneBenchmark/DroneBenchmark.tscn</c>);
/// <c>--quit-when-done</c> closes the window at the end, <c>--stage=N</c> starts at stage N (from 1) and
/// <c>--stages=2,5</c> runs only those.
/// </summary>
[GlobalClass]
public partial class DroneBenchmark : Node3D
{
    private const double WarmupSeconds = 2;
    private const double MeasureSeconds = 6;
    /// <summary>Room per ship in the crowd, in metres (a ship with its drone formation is about 25 m across).</summary>
    private const float SpacingPerShip = 14f;
    private const float PitchDegrees = 45f;

    /// <summary>Ten drones: the count in the low bits, then two bits each, 1 for a Sentinel (<c>DroneLook</c>).</summary>
    private const int TenSentinels = 10 | 0x55555 << 4;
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
        new(150, TenSentinels, "10 Nöbetçi, savaş", Battle: true),
        new(250, TenSentinels, "10 Nöbetçi, savaş", Battle: true),
        new(1, 0, "boş uzay"),
        new(1, 0, "gezegenli uzay, 1-1", SkyOf: 101),
        new(150, TenSentinels, "10 Nöbetçi, gezegenli uzay, 1-1", SkyOf: 101),
    ];

    /// <summary>In battle stages each ship fires a laser about this often, and a three-rocket salvo every fourth time.</summary>
    private const double ShotIntervalSeconds = 1;
    private const double ExplosionsPerSecond = 5;
    private const int LootBoxes = 40;
    private static readonly Color LaserColor = new(0.5f, 1f, 0.5f);
    private static readonly Color DamageColor = new(1f, 0.95f, 0.6f);

    [Export] public PackedScene ShipScene { get; set; } = null!;
    [Export] public Camera3D Camera { get; set; } = null!;
    [Export] public Label Status { get; set; } = null!;
    [Export] public SpaceSky Sky { get; set; } = null!;
    [Export] public PackedScene LaserScene { get; set; } = null!;
    [Export] public PackedScene DamageNumberScene { get; set; } = null!;
    [Export] public PackedScene ExplosionScene { get; set; } = null!;

    private readonly List<ShipView> _ships = [];
    private readonly List<string> _results = [];
    private readonly List<double> _frameMs = [];
    private readonly List<double> _shotTimers = [];
    private readonly List<Node> _effects = [];
    private double _processMs;
    private double _renderCpuMs;
    private double _renderGpuMs;
    private double _untilExplosion;
    private ulong _processStartUsec;
    private double _lastProcessMs;
    private readonly RandomNumberGenerator _random = new();
    private int _stage = -1;
    /// <summary>The stages to run (indexes into <see cref="Stages"/>), in order.</summary>
    private List<int> _plan = [];
    private int _planStep = -1;
    private double _stageTime;
    private double _lastUsec;
    private float _area;
    private int _nextId = 1;
    private string _logPath = "";
    private bool _done;

    private readonly record struct Stage(int Ships, int Drones, string Label, bool Battle = false, int SkyOf = 0);

    private static double ServerNow => NetworkClient.Instance.FrameServerMs;

    public override void _Ready()
    {
        _random.Seed = 12345; // the same courses every run
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        // Game code: from the start of the frame's processing (before any node) until the renderer starts drawing.
        GetTree().ProcessFrame += OnProcessFrame;
        RenderingServer.FramePreDraw += OnFramePreDraw;
        var devDir = Path.Combine(Path.GetDirectoryName(ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\'))!, ".dev");
        Directory.CreateDirectory(devDir);
        _logPath = Path.Combine(devDir, "benchmark.log");
        File.WriteAllText(_logPath, "");
        var size = GetViewport().GetVisibleRect().Size;
        Log($"[FPS testi] Başladı: {RenderingServer.GetVideoAdapterName()}, {size.X}x{size.Y}, V-Sync kapalı. " +
            $"Her aşama {WarmupSeconds} sn ısınma + {MeasureSeconds} sn ölçüm; bütün gemiler ekranda.");
        _plan = Enumerable.Range(0, Stages.Length).ToList();
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--stage=") && int.TryParse(arg["--stage=".Length..], out var first))
                _plan = Enumerable.Range(Math.Clamp(first, 1, Stages.Length) - 1, Stages.Length - Math.Clamp(first, 1, Stages.Length) + 1).ToList();
            if (arg.StartsWith("--stages="))
                _plan = arg["--stages=".Length..].Split(',')
                    .Select(part => int.TryParse(part, out var n) ? n - 1 : -1)
                    .Where(n => n >= 0 && n < Stages.Length).ToList();
        }
        if (_plan.Count == 0) _plan = Enumerable.Range(0, Stages.Length).ToList();
        NextStage();
    }

    public override void _ExitTree()
    {
        GetTree().ProcessFrame -= OnProcessFrame;
        RenderingServer.FramePreDraw -= OnFramePreDraw;
    }

    private void OnProcessFrame() => _processStartUsec = Time.GetTicksUsec();

    private void OnFramePreDraw() => _lastProcessMs = (Time.GetTicksUsec() - _processStartUsec) / 1000.0;

    public override void _Process(double delta)
    {
        if (Input.IsKeyPressed(Key.Escape)) GetTree().Quit();
        if (_done) return;

        Wander();
        if (Stages[_stage].Battle) Fight(delta);
        var now = Time.GetTicksUsec();
        if (_lastUsec > 0 && _stageTime >= WarmupSeconds)
        {
            _frameMs.Add((now - _lastUsec) / 1000.0);
            // Last frame's: the process time of this frame is not known yet.
            _processMs += _lastProcessMs;
            var viewport = GetViewport().GetViewportRid();
            _renderCpuMs += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport);
            _renderGpuMs += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
        }
        _lastUsec = now;
        _stageTime += delta;

        var stage = Stages[_stage];
        Status.Text = $"FPS testi  {_planStep + 1}/{_plan.Count}: {stage.Ships} gemi, {stage.Label}  " +
                      $"({(_stageTime < WarmupSeconds ? "ısınma" : "ölçülüyor")})   FPS {Engine.GetFramesPerSecond():0}\n" +
                      string.Join("\n", _results);
        if (_stageTime >= WarmupSeconds + MeasureSeconds) FinishStage();
    }

    private void NextStage()
    {
        _stage = _plan[++_planStep];
        ClearStage();
        var stage = Stages[_stage];
        _area = Mathf.Sqrt(stage.Ships) * SpacingPerShip / 2f;
        for (var i = 0; i < stage.Ships; i++) Spawn(stage.Drones);
        if (stage.Battle)
        {
            foreach (var _ in _ships) _shotTimers.Add(_random.RandfRange(0f, (float)ShotIntervalSeconds));
            for (var i = 0; i < LootBoxes; i++)
            {
                var at = RandomPoint();
                var box = new LootBox { LootId = i, GamePosition = at };
                AddChild(box);
                box.Position = WorldCoords.ToGodot(at, -LootBox.Depth);
                _effects.Add(box);
            }
        }
        // The sky of a map (its planet, star and nebula), with the crowd at the map's centre.
        var skyMap = stage.SkyOf == 0 ? null : MapCatalog.Get(stage.SkyOf);
        Sky.Position = skyMap is null ? Vector3.Zero : -WorldCoords.ToGodot(skyMap.Center);
        Sky.Show(skyMap);
        FitCamera();
        _frameMs.Clear();
        _processMs = _renderCpuMs = _renderGpuMs = 0;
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
        var frames = _frameMs.Count;
        var line = $"{stage.Ships,4} gemi, {drones,5} dron ({stage.Label}): ort. {1000 / average,6:0} FPS ({average:0.00} ms), " +
                   $"%1 en kötü {1000 / worstPercent,6:0} FPS, en uzun kare {sorted[^1]:0.0} ms, " +
                   $"oyun kodu {_processMs / frames:0.00} ms, çizim CPU {_renderCpuMs / frames:0.00} ms, GPU {_renderGpuMs / frames:0.00} ms, " +
                   $"{drawCalls} çizim çağrısı, {objects} nesne, {triangles / 1000} bin üçgen";
        _results.Add(line);
        Log($"[FPS testi] {line}");
        if (_planStep + 1 < _plan.Count)
        {
            NextStage();
            return;
        }
        _done = true;
        ClearStage();
        Status.Text = "FPS testi bitti (Esc kapatır).\n" + string.Join("\n", _results);
        Log("[FPS testi] Bitti.");
        if (OS.GetCmdlineUserArgs().Contains("--quit-when-done")) GetTree().Quit();
    }

    private void ClearStage()
    {
        foreach (var ship in _ships) ship.QueueFree();
        _ships.Clear();
        _shotTimers.Clear();
        foreach (var node in _effects)
            if (IsInstanceValid(node)) node.QueueFree();
        _effects.Clear();
    }

    /// <summary>
    /// Battle: every ship fires a laser at another ship about once a second (a damage number where it lands) and a
    /// three-rocket salvo every fourth shot; explosions go off among the ships. The same calls the game makes.
    /// </summary>
    private void Fight(double delta)
    {
        for (var i = 0; i < _ships.Count; i++)
        {
            _shotTimers[i] -= delta;
            if (_shotTimers[i] > 0) continue;
            _shotTimers[i] += ShotIntervalSeconds;
            var attacker = _ships[i];
            var target = _ships[(i + 1 + _random.RandiRange(0, _ships.Count - 2)) % _ships.Count];
            var bolt = LaserScene.Instantiate<LaserBolt>();
            AddChild(bolt);
            bolt.Launch(attacker.GlobalPosition, target, LaserColor, landed =>
            {
                var number = DamageNumberScene.Instantiate<DamageNumber>();
                AddChild(number);
                number.Pop(landed with { Y = 0f }, "-1250", DamageColor);
            });
            if (_random.Randf() < 0.25f)
            {
                var seed = _random.RandiRange(0, ushort.MaxValue);
                for (var r = 0; r < 3; r++)
                {
                    var rocket = new GuidedRocket();
                    AddChild(rocket);
                    rocket.Launch(attacker, target, RocketFlight.LaunchAngle(seed, r, 3), r * RocketFlight.SalvoGapMs / 1000f);
                }
            }
        }
        _untilExplosion -= delta;
        while (_untilExplosion <= 0)
        {
            _untilExplosion += 1 / ExplosionsPerSecond;
            var explosion = ExplosionScene.Instantiate<Explosion>();
            AddChild(explosion);
            explosion.Play(WorldCoords.ToGodot(RandomPoint()), 8f);
        }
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
