#if TOOLS
using System.Diagnostics;
using System.Threading;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// Editor panel for testing without a terminal: starts the local zone server (also automatically when the game is
/// run with F5), adds bot ships and extra game windows, and shows the server log.
/// <para>
/// Buttons are connected by method name (not lambdas) so the connections survive the editor's C# reload after
/// each build. Started processes are not stopped when the plugin reloads, only by the buttons or when the editor
/// closes.
/// </para>
/// </summary>
[Tool]
public partial class DevLauncherPlugin : EditorPlugin
{
    private const double RefreshSeconds = 0.25;
    private const int ServerStartTimeoutMs = 10_000;
    private const int MaxLogCharacters = 60_000;

    private EditorDock? _dock;
    private Label _status = null!;
    private CheckBox _autoStart = null!;
    private CheckBox _windowed = null!;
    private TextEdit _log = null!;
    private DevProcesses _processes = null!;
    private LogTail _serverLog = null!;
    private double _untilRefresh;
    private int _botNumber;
    private int _windowNumber;

    public override void _EnterTree()
    {
        _processes = new DevProcesses();
        _serverLog = new LogTail(_processes.ServerLogPath);

        _dock = new EditorDock
        {
            Title = "Sunucu",
            DefaultSlot = EditorDock.DockSlot.Bottom,
            AvailableLayouts = EditorDock.DockLayout.All,
        };
        _dock.AddChild(BuildPanel());
        AddDock(_dock);
        Refresh();
        GD.Print("[DevLauncher] Sunucu paneli hazır (alt panel: Sunucu).");
    }

    public override void _ExitTree()
    {
        if (_dock is null) return;
        RemoveDock(_dock);
        _dock.QueueFree();
        _dock = null;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            _processes?.StopAll();
    }

    /// <summary>Called before the game runs (F5 and friends): makes sure a server is there to connect to.</summary>
    public override bool _Build()
    {
        if (!_autoStart.ButtonPressed || DevProcesses.IsServerPortOpen()) return true;

        Append("F5: sunucu başlatılıyor...");
        Append(_processes.StartServer());

        var clock = Stopwatch.StartNew();
        while (!DevProcesses.IsServerPortOpen() && clock.ElapsedMilliseconds < ServerStartTimeoutMs)
            Thread.Sleep(100);
        if (!DevProcesses.IsServerPortOpen())
            Append("Sunucu henüz dinlemiyor; oyun bağlanana kadar tekrar deneyecek.");

        return true; // never block running the game; the client retries the connection
    }

    public override void _Process(double delta)
    {
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        Refresh();
    }

    // ---- Buttons ----

    public void OnStartServer() => Append(_processes.StartServer());

    public void OnStopServer() => Append(_processes.StopServer());

    public void OnRestartServer()
    {
        Append(_processes.StopServer());
        Append(_processes.StartServer());
    }

    public void OnAddBot() =>
        Append(_processes.StartClient($"Bot{++_botNumber}", headless: !_windowed.ButtonPressed, autopilot: true));

    public void OnAddWindow() =>
        Append(_processes.StartClient($"Pilot{++_windowNumber + 1}", headless: false, autopilot: false));

    public void OnStopClients() => Append(_processes.StopClients());

    public void OnStopAll()
    {
        _processes.StopAll();
        Append("Sunucu ve tüm istemciler kapatıldı.");
    }

    public void OnClearLog() => _log.Text = "";

    // ---- UI ----

    private Control BuildPanel()
    {
        var root = new VBoxContainer { Name = "DevLauncher", CustomMinimumSize = new Vector2(0, 220) };

        _status = new Label();
        root.AddChild(_status);

        var serverRow = new HBoxContainer();
        serverRow.AddChild(MakeButton("Sunucuyu Başlat", MethodName.OnStartServer));
        serverRow.AddChild(MakeButton("Yeniden Başlat", MethodName.OnRestartServer, "Kodu derler ve sunucuyu yeniden açar."));
        serverRow.AddChild(MakeButton("Durdur", MethodName.OnStopServer));
        _autoStart = new CheckBox
        {
            Text = "F5'te sunucuyu başlat",
            ButtonPressed = true,
            TooltipText = "Oyunu çalıştırırken sunucu kapalıysa önce onu derleyip başlatır.",
        };
        serverRow.AddChild(_autoStart);
        root.AddChild(serverRow);

        var clientRow = new HBoxContainer();
        clientRow.AddChild(MakeButton("+ Bot", MethodName.OnAddBot, "Kendi kendine dolaşan bir gemi ekler."));
        _windowed = new CheckBox { Text = "Pencereli", TooltipText = "Bot kendi oyun penceresiyle açılsın." };
        clientRow.AddChild(_windowed);
        clientRow.AddChild(MakeButton("+ Oyuncu Penceresi", MethodName.OnAddWindow, "Elle kontrol edebileceğin ikinci bir oyun penceresi."));
        clientRow.AddChild(MakeButton("İstemcileri Kapat", MethodName.OnStopClients));
        clientRow.AddChild(MakeButton("Hepsini Kapat", MethodName.OnStopAll));
        clientRow.AddChild(MakeButton("Kaydı Temizle", MethodName.OnClearLog));
        root.AddChild(clientRow);

        _log = new TextEdit
        {
            Editable = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            WrapMode = TextEdit.LineWrappingMode.Boundary,
        };
        root.AddChild(_log);
        return root;
    }

    private Button MakeButton(string text, StringName method, string tooltip = "")
    {
        var button = new Button { Text = text, TooltipText = tooltip };
        button.Connect(BaseButton.SignalName.Pressed, new Callable(this, method));
        return button;
    }

    private void Refresh()
    {
        if (_serverLog.ReadNew() is { } text) AppendRaw(text);

        var server = DevProcesses.IsServerPortOpen()
            ? _processes.OwnServerPid is { } pid ? $"çalışıyor (PID {pid})" : "çalışıyor (dışarıdan başlatılmış)"
            : "kapalı";
        _status.Text = $"Sunucu: {server}   |   Ek istemciler: {_processes.ClientCount}";
    }

    private void Append(string line) => AppendRaw($"[Panel] {line}\n");

    private void AppendRaw(string text)
    {
        var all = _log.Text + text;
        if (all.Length > MaxLogCharacters) all = all[^MaxLogCharacters..];
        _log.Text = all;
        _log.ScrollVertical = _log.GetLineCount();
    }
}
#endif
