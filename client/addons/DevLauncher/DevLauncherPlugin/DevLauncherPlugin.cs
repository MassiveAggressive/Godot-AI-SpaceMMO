#if TOOLS
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// The "Sunucu" screen of the editor, next to 2D, 3D and Script: testing without a terminal. Starts the local
/// servers, the zone servers and the account API (also automatically when the game is run with F5), adds test players,
/// extra game windows and load-test bots, and shows the server, API and bot logs. Test players log in by themselves
/// with accounts named after them. This class has the commands and keeps the screen (<see cref="DevScreen"/>) up to
/// date, seldom while it is hidden.
/// <para>
/// Survives the editor's C# reload after each build: that reload keeps the nodes and their plain fields, but plain
/// C# objects in fields are lost. So the process manager is recreated on demand (its state is in files), the
/// log offsets are in a Godot dictionary, controls are looked up by name if their fields come back empty, and buttons
/// are connected by method name rather than lambdas. Started processes keep running through a reload; they are
/// stopped by the buttons or when the editor closes.
/// </para>
/// </summary>
[Tool]
public partial class DevLauncherPlugin : EditorPlugin
{
    public const int BotsPerClick = 100;

    private const double RefreshSeconds = 0.5;
    private const double HiddenRefreshSeconds = 2;
    private const int ServerStartTimeoutMs = 10_000;

    private EditorDock? _dock;
    private Control? _screen;
    private DevProcesses? _processes;
    /// <summary>How far each log file was read, by path.</summary>
    private Godot.Collections.Dictionary<string, long> _logOffsets = [];
    private double _sinceRefresh;
    /// <summary>A server died on its own; until the servers are started or stopped.</summary>
    private bool _crashed;

    private DevProcesses Processes => _processes ??= new DevProcesses();

    public override void _EnterTree()
    {
        Processes.ForgetDead();
        _screen = DevScreen.Create(this);
        _dock = new EditorDock
        {
            Title = "Sunucu",
            // Not the title: the editor remembers where a dock was by this key, and "Sunucu" used to be at the bottom.
            LayoutKey = "SpaceMmoServer",
            IconName = "MultiplayerSynchronizer",
            DefaultSlot = EditorDock.DockSlot.MainScreen,
            AvailableLayouts = EditorDock.DockLayout.MainScreen | EditorDock.DockLayout.Floating,
        };
        _dock.AddChild(_screen);
        AddDock(_dock);
        Refresh();
        RunGameInOwnWindowOnce();
    }

    /// <summary>
    /// The editor runs the game inside its Game tab by default, where the window cannot be resized or made full
    /// screen. This project wants its own window, so the per-project "embed on play" option is turned off once.
    /// The Game tab's menu can turn it back on; that choice is then kept. The Game tab reads the option at editor
    /// start, so the first time this takes effect after an editor restart.
    /// </summary>
    private static void RunGameInOwnWindowOnce()
    {
        var settings = EditorInterface.Singleton.GetEditorSettings();
        if (settings.GetProjectMetadata("spacemmo", "own_window_applied", false).AsBool()) return;
        settings.SetProjectMetadata("game_view", "embed_on_play", false);
        settings.SetProjectMetadata("spacemmo", "own_window_applied", true);
        GD.Print("[DevLauncher] Oyun artık F5'te kendi penceresinde açılacak (editörü yeniden başlatınca).");
    }

    /// <summary>The editor is closing (or the plugin was turned off): everything started from here closes with it.</summary>
    public override void _ExitTree()
    {
        Processes.StopAll();
        if (!IsInstanceValid(_dock)) _dock = FindScreen()?.GetParent() as EditorDock;
        if (_dock is not null)
        {
            RemoveDock(_dock);
            _dock.QueueFree();
        }
        _dock = null;
        _screen = null;
    }

    /// <summary>Called before the game runs (F5 and friends): makes sure a server is there to connect to.</summary>
    public override bool _Build()
    {
        if (Processes.IsStopping) Append(Processes.StopServer()); // being restarted: done here instead
        if (DevProcesses.AreServersUp() || Processes.IsBuilding) return true;

        // Waits for the build: the game's own build runs right after, and two builds of the shared project at
        // once would collide. Running the game shows a busy editor anyway.
        Append("F5: sunucular başlatılıyor...");
        Start(wait: true);

        var clock = Stopwatch.StartNew();
        while (!DevProcesses.AreServersUp() && clock.ElapsedMilliseconds < ServerStartTimeoutMs)
            Thread.Sleep(100);
        if (!DevProcesses.AreServersUp())
            Append("Sunucular henüz dinlemiyor; oyun bağlanana kadar tekrar deneyecek.");

        return true; // never block running the game; the client retries the connection
    }

    public override void _Process(double delta)
    {
        _sinceRefresh += delta;
        if (_sinceRefresh < RefreshSeconds) return;
        var visible = IsInstanceValid(_screen) && _screen!.IsVisibleInTree();
        if (visible || _sinceRefresh >= HiddenRefreshSeconds) Refresh();
    }

    // ---- Buttons ----

    /// <summary>Starts the servers, or stops them if any of them is running.</summary>
    public void OnToggleServer()
    {
        if (Processes.TakeSnapshot().HasOwnServer) Stop(restart: false);
        else Start(wait: false);
        Refresh();
    }

    public void OnRestartServer()
    {
        Stop(restart: true);
        Refresh();
    }

    private void Start(bool wait)
    {
        _crashed = false;
        Append(Processes.StartServer(wait));
    }

    private void Stop(bool restart)
    {
        _crashed = false;
        Append(Processes.BeginStop(restart));
    }

    public void OnAddBot() => Do(Processes.StartPlayer(autopilot: true));

    public void OnAddWindow() => Do(Processes.StartPlayer(autopilot: false));

    public void OnAddLoadBots() => Do(Processes.StartBots(BotsPerClick));

    /// <summary>Closes every player opened from this screen; the servers stay.</summary>
    public void OnStopPlayers() => Do(Processes.StopPlayers());

    /// <summary>The close button of a row of the players' table; its id is the process.</summary>
    public void OnClosePlayer(TreeItem row, int column, int id, int mouseButton) => Do(Processes.StopPlayer(id));

    public void OnStartBenchmark() => Do(Processes.StartBenchmark());

    public void OnStartFormationEditor() => Do(Processes.StartFormationEditor());

    private void Do(string message)
    {
        Append(message);
        Refresh();
    }

    // ---- Screen ----

    private Control? FindScreen()
    {
        if (!IsInstanceValid(_screen))
            _screen = EditorInterface.Singleton.GetBaseControl().FindChild(DevScreen.NodeName, true, false) as Control;
        return _screen;
    }

    /// <summary>The screen, built again in its dock if it was built by older code. Null if there is none.</summary>
    private DevScreen? Screen
    {
        get
        {
            if (FindScreen() is not { } found) return null;
            if (found is DevScreen screen && DevScreen.IsCurrent(screen)) return screen;

            if (found.GetParent() is not { } dock) return null;
            dock.RemoveChild(found);
            found.QueueFree();
            screen = DevScreen.Create(this);
            dock.AddChild(screen);
            _screen = screen;
            return screen;
        }
    }

    private void Refresh()
    {
        _sinceRefresh = 0;
        if (Screen is not { } screen) return;

        if (Processes.PollStop() is { } stopped) Append(stopped);
        if (Processes.PollBuild() is { } built) Append(built);
        if (!Processes.IsBuilding && !Processes.IsStopping) TakeRestartRequest();

        var now = Processes.TakeSnapshot();
        foreach (var name in Processes.TakeCrashes())
        {
            _crashed = true;
            Append(DevResult.Failure($"{name} beklenmedik şekilde kapandı; nedeni yukarıdaki son satırlarında olabilir."));
        }
        ReadLogs(screen, now);
        screen.ShowState(now, _crashed);
        if (IsInstanceValid(_dock)) _dock!.TitleColor = _crashed ? DevUi.Bad : Colors.Transparent;
    }

    private void ReadLogs(DevScreen screen, DevSnapshot now)
    {
        foreach (var path in Processes.TakeStartedLogs()) _logOffsets[path] = 0;

        foreach (var zone in DevZone.All)
        {
            if (ReadLog(Processes.ZoneLogPath(zone)) is not { } text) continue;
            screen.Servers.ReadStats(zone.Kind, text);
            screen.Log.Append(DevLogSource.Zone, text);
        }
        if (ReadLog(Processes.ApiLogPath) is { } api) screen.Log.Append(DevLogSource.Api, api);
        foreach (var bots in now.Processes.Where(process => process.Kind == DevProcesses.BotsKind))
            if (ReadLog(Processes.BotsLogPath(bots)) is { } text) screen.Log.Append(DevLogSource.Bots, text);
        if (ReadLog(Processes.BenchmarkLogPath) is { } results) screen.Log.Append(DevLogSource.Benchmark, results);
    }

    /// <summary>What was written since the last time. A file met for the first time is from an earlier session: only what follows.</summary>
    private string? ReadLog(string path)
    {
        if (!_logOffsets.TryGetValue(path, out var offset)) offset = LogTail.EndOf(path);
        var text = LogTail.ReadNew(path, ref offset);
        _logOffsets[path] = offset;
        return text;
    }

    /// <summary>
    /// <c>.dev/restart.request</c>, left when the server code changed (by Claude after a change, or anyone): the
    /// panel's servers, if up, are restarted as with the button (pilots saved, code built). Closed servers are left
    /// alone: F5 builds and starts them anyway.
    /// </summary>
    private void TakeRestartRequest()
    {
        var request = Path.Combine(Processes.DevDir, "restart.request");
        if (!File.Exists(request)) return;
        File.Delete(request);
        if (!Processes.TakeSnapshot().HasOwnServer)
        {
            Append("Sunucu kodu değişti; sunucular kapalı, F5'te yeni kodla açılacak.");
            return;
        }
        Append("Sunucu kodu değişti: sunucular yeniden başlatılıyor...");
        Stop(restart: true);
    }

    private void Append(DevResult message)
    {
        if (Screen is not { } screen)
        {
            GD.Print(message.Text);
            return;
        }
        var mark = message.Failed ? "[Panel HATA]" : "[Panel]";
        // Each line of a message gets a beginning of its own, except a failure's: those are what went wrong.
        var lines = message.Text.TrimEnd().Split('\n');
        var begin = $"{DateTime.Now:HH:mm:ss.fff} {mark} ";
        screen.Log.Append(DevLogSource.Panel, begin + string.Join("\n" + (message.Failed ? "" : begin), lines));
    }
}
#endif
