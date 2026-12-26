#if TOOLS
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// The "Sunucu" screen of the editor, next to 2D, 3D and Script: testing without a terminal. Starts the local
/// servers, the zone servers and the account API (also automatically when the game is run with F5), adds test players,
/// extra game windows and load-test bots, and shows the server, API and bot logs. Test players log in by themselves
/// with accounts named after them.
/// <para>
/// Survives the editor's C# reload after each build: that reload keeps this node and its plain fields, but plain
/// C# objects in fields are lost. So the process manager is recreated on demand (its state is in a file), the
/// log offset is a plain number, UI controls are looked up by name, and buttons
/// are connected by method name rather than lambdas. Started processes keep running through a reload; they are
/// stopped by the buttons or when the editor closes.
/// </para>
/// </summary>
[Tool]
public partial class DevLauncherPlugin : EditorPlugin
{
    private const double RefreshSeconds = 0.25;
    private const int ServerStartTimeoutMs = 10_000;
    private const int MaxLogCharacters = 60_000;
    private const string PanelName = "SpaceMmoServerScreen";
    private const int BotsPerClick = 100;
    private const string ApiStatus = "Api";
    private const string DatabaseStatus = "Database";

    private static readonly Color Running = new(0.45f, 0.85f, 0.5f);
    private static readonly Color Busy = new(0.95f, 0.78f, 0.35f);
    private static readonly Color Closed = new(0.6f, 0.6f, 0.6f);
    private static readonly Color Failed = new(0.95f, 0.45f, 0.4f);

    private EditorDock? _dock;
    private Control? _screen;
    private DevProcesses? _processes;
    private long _logOffset;
    private long _zoneBLogOffset;
    private long _botLogOffset;
    private long _apiLogOffset;
    private long _benchmarkLogOffset;
    private double _untilRefresh;
    private int _botNumber;
    private int _windowNumber;

    private DevProcesses Processes => _processes ??= new DevProcesses();

    public override void _EnterTree()
    {
        _screen = BuildScreen();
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

    public override void _ExitTree()
    {
        if (!IsInstanceValid(_dock)) _dock = Screen?.GetParent() as EditorDock;
        if (_dock is not null)
        {
            RemoveDock(_dock);
            _dock.QueueFree();
        }
        _dock = null;
        _screen = null;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            Processes.StopAll();
    }

    /// <summary>Called before the game runs (F5 and friends): makes sure a server is there to connect to.</summary>
    public override bool _Build()
    {
        if (DevProcesses.AreServersUp() || Processes.IsBuilding) return true;

        // Waits for the build: the game's own build runs right after, and two builds of the shared project at
        // once would collide. Running the game shows a busy editor anyway.
        Append("F5: sunucular başlatılıyor...");
        Append(Processes.StartServer(wait: true));

        var clock = Stopwatch.StartNew();
        while (!DevProcesses.AreServersUp() && clock.ElapsedMilliseconds < ServerStartTimeoutMs)
            Thread.Sleep(100);
        if (!DevProcesses.AreServersUp())
            Append("Sunucular henüz dinlemiyor; oyun bağlanana kadar tekrar deneyecek.");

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

    /// <summary>Starts the servers, or stops them if any of them is running.</summary>
    public void OnToggleServer() =>
        Append(HasOwnServer ? Processes.StopServer() : Processes.StartServer(wait: false));

    public void OnRestartServer()
    {
        Append(Processes.StopServer());
        Append(Processes.StartServer(wait: false));
    }

    public void OnAddBot() => Append(Processes.StartClient($"Test{++_botNumber}", autopilot: true));

    public void OnAddWindow() => Append(Processes.StartClient($"Pilot{++_windowNumber + 1}", autopilot: false));

    public void OnAddLoadBots() => Append(Processes.StartBots(BotsPerClick));

    /// <summary>Closes everything opened from this screen except the servers.</summary>
    public void OnStopPlayers()
    {
        if (Processes.ClientCount > 0) Append(Processes.StopClients());
        if (Processes.BotProcessCount > 0) Append(Processes.StopBots());
    }

    public void OnStartBenchmark() => Append(Processes.StartBenchmark());

    public void OnStartFormationEditor() => Append(Processes.StartFormationEditor());

    /// <summary>Lists the hangar copies of the pilot named in the history section (newest first) into the log.</summary>
    public void OnShowHangarHistory()
    {
        if (HistoryField("HistoryPilot") is not { } pilot) return;
        Append(HangarHistoryClient.List(pilot));
    }

    /// <summary>Puts back the copy numbered in the history section (the pilot must be out of the game).</summary>
    public void OnRestoreHangar()
    {
        if (HistoryField("HistoryPilot") is not { } pilot) return;
        if (HistoryField("HistoryCopy") is not { } copy) return;
        if (!long.TryParse(copy.TrimStart('#'), out var id))
        {
            Append("Kopya numarası bir sayı olmalı (listede # ile başlayan).");
            return;
        }
        Append(HangarHistoryClient.Restore(pilot, id));
    }

    /// <summary>The text of a history field, or null (and a hint in the log) if it is empty.</summary>
    private string? HistoryField(string name)
    {
        var text = Find<LineEdit>(name)?.Text.Trim();
        if (!string.IsNullOrEmpty(text)) return text;
        Append(name == "HistoryPilot" ? "Kayıt geçmişi için pilot adını yaz." : "Geri yüklenecek kopyanın numarasını yaz.");
        return null;
    }

    public void OnClearLog()
    {
        if (Find<TextEdit>("Log") is { } log) log.Text = "";
    }

    // ---- UI ----

    /// <summary>Tools in a narrow column on the left, the log over the rest of the screen.</summary>
    private Control BuildScreen()
    {
        var scale = EditorInterface.Singleton.GetEditorScale();
        var root = new HBoxContainer
        {
            Name = PanelName,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        root.AddThemeConstantOverride("separation", (int)(12 * scale));

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(250 * scale, 0),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        var tools = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(tools);
        root.AddChild(scroll);

        AddSection(tools, "Sunucular", "F5'te kapalıysa kendiliğinden derlenip açılırlar; editör kapanınca kapanırlar.");
        foreach (var zone in DevZone.All) AddStatus(tools, zone.Kind, $"Oyun sunucusu {zone.Name}", zone.MapNames);
        AddStatus(tools, ApiStatus, "Hesap API", "Kayıt, giriş ve oyun biletleri.");
        AddStatus(tools, DatabaseStatus, "Veritabanı", "PostgreSQL; Windows ile birlikte açılır.");
        var serverRow = new HBoxContainer();
        serverRow.AddChild(MakeButton("Başlat", MethodName.OnToggleServer, "Oyun sunucularını ve hesap API'sini derleyip başlatır; çalışıyorlarsa pilotları kaydedip durdurur.", "ToggleServer"));
        serverRow.AddChild(MakeButton("Yeniden Başlat", MethodName.OnRestartServer, "Kodu derler ve sunucuları yeniden açar. Çevrimiçi pilotlar önce kaydedilir.", "RestartServer"));
        tools.AddChild(serverRow);

        AddSection(tools, "Oyuncular");
        tools.AddChild(MakeButton("+ Oyuncu Penceresi", MethodName.OnAddWindow, "Elle kontrol edebileceğin ikinci bir oyun penceresi. Kendi adıyla hesabına kendisi girer."));
        tools.AddChild(MakeButton("+ Test Oyuncusu", MethodName.OnAddBot, "Penceresiz, otomatik pilotla avlanan gerçek bir oyun istemcisi. Kendi adıyla hesabına kendisi girer."));
        tools.AddChild(MakeButton($"+ {BotsPerClick} Yük Botu", MethodName.OnAddLoadBots,
            "Hafif sahte oyuncular: sunucunun kaç oyuncu kaldırdığını ölçmek için. Sunucu her 10 sn'de tick süresini, işlemciyi, belleği ve bant genişliğini kayda yazar."));
        tools.AddChild(MakeButton("Oyuncuları Kapat", MethodName.OnStopPlayers, "Buradan açılan pencereleri, test oyuncularını ve yük botlarını kapatır. Sunucular ve F5 ile açılan oyun açık kalır.", "StopPlayers"));

        AddSection(tools, "Araçlar");
        tools.AddChild(MakeButton("Formasyon Editörü", MethodName.OnStartFormationEditor,
            "Dronların dizilimini elle düzenle. Her değişiklik hemen kaydedilir; açık oyun bir saniye içinde gösterir."));
        tools.AddChild(MakeButton("FPS Testi", MethodName.OnStartBenchmark,
            "Sunucusuz, kendi penceresinde: 50'den 400'e kadar uçan gemi ve dronları. Sonuçları kayda yazar."));

        AddSection(tools, "Kayıt Geçmişi",
            "Pilotun envanteri, sahip olunanlar her değiştiğinde önceki hâliyle saklanır: son 20 kopya, 30 gün boyunca " +
            "her günün sonuncusu. Bozulan bir kaydı buradan eski hâline döndürebilirsin. Sunucular açık olmalı.");
        AddFieldRow(tools, "HistoryPilot", "Pilot adı", MakeButton("Göster", MethodName.OnShowHangarHistory,
            "Pilotun kopyalarını en yenisi üstte kayda yazar: ne zaman, neden alındığı ve içindekiler."));
        AddFieldRow(tools, "HistoryCopy", "Kopya no", MakeButton("Geri Yükle", MethodName.OnRestoreHangar,
            "Numarası yazılan kopyayı pilotun envanterine (ve kredisine) geri koyar. Pilot oyundaysa yapılmaz. " +
            "Değiştirilen hâl de geçmişe kopyalanır, yani geri yükleme de geri alınabilir."));

        var logColumn = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var logHeader = new HBoxContainer();
        logHeader.AddChild(new Label { Text = "Kayıt", ThemeTypeVariation = "HeaderSmall", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var clear = MakeButton("Temizle", MethodName.OnClearLog);
        clear.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        logHeader.AddChild(clear);
        logColumn.AddChild(logHeader);
        logColumn.AddChild(new TextEdit
        {
            Name = "Log",
            Editable = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            WrapMode = TextEdit.LineWrappingMode.Boundary,
        });
        root.AddChild(logColumn);
        return root;
    }

    private static void AddSection(Container parent, string title, string tooltip = "")
    {
        if (parent.GetChildCount() > 0) parent.AddChild(new HSeparator());
        parent.AddChild(new Label
        {
            Text = title,
            ThemeTypeVariation = "HeaderSmall",
            TooltipText = tooltip,
            MouseFilter = Control.MouseFilterEnum.Pass,
        });
    }

    /// <summary>A line with a name on the left and a state on the right, set later by <see cref="SetStatus"/>.</summary>
    private static void AddStatus(Container parent, string name, string title, string tooltip)
    {
        var row = new HBoxContainer { TooltipText = tooltip };
        row.AddChild(new Label { Text = title, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        row.AddChild(new Label { Name = StatusName(name) });
        parent.AddChild(row);
    }

    private static string StatusName(string name) => $"Status_{name}";

    private void SetStatus(string name, string text, Color color)
    {
        if (Find<Label>(StatusName(name)) is not { } label) return;
        label.Text = text;
        label.SelfModulate = color;
    }

    private static void AddFieldRow(Container parent, string name, string placeholder, Button button)
    {
        var row = new HBoxContainer();
        row.AddChild(new LineEdit { Name = name, PlaceholderText = placeholder, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        row.AddChild(button);
        parent.AddChild(row);
    }

    private Button MakeButton(string text, StringName method, string tooltip = "", string name = "")
    {
        var button = new Button { Text = text, TooltipText = tooltip, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        if (name.Length > 0) button.Name = name;
        button.Connect(BaseButton.SignalName.Pressed, new Callable(this, method));
        return button;
    }

    /// <summary>
    /// The screen's root. After a C# reload the field may come back empty while the screen is still in the editor, so
    /// it is looked up by name then.
    /// </summary>
    private Control? Screen
    {
        get
        {
            if (!IsInstanceValid(_screen))
                _screen = EditorInterface.Singleton.GetBaseControl().FindChild(PanelName, true, false) as Control;
            return _screen;
        }
    }

    private T? Find<T>(string name) where T : Node => Screen?.FindChild(name, true, false) as T;

    /// <summary>Any server started from here is running.</summary>
    private bool HasOwnServer =>
        DevZone.All.Any(zone => Processes.OwnZonePid(zone) is not null) || Processes.OwnApiPid is not null;

    private void Refresh()
    {
        if (Screen is null) return;

        if (Processes.PollBuild() is { } buildResult) Append(buildResult);
        if (LogTail.ReadNew(Processes.ZoneLogPath(DevZone.All[0]), ref _logOffset) is { } text) AppendRaw(text);
        if (LogTail.ReadNew(Processes.ZoneLogPath(DevZone.All[1]), ref _zoneBLogOffset) is { } zoneBText) AppendRaw(zoneBText);
        if (LogTail.ReadNew(Processes.BotsLogPath, ref _botLogOffset) is { } botText) AppendRaw(botText);
        if (LogTail.ReadNew(Processes.ApiLogPath, ref _apiLogOffset) is { } apiText) AppendRaw(apiText);
        if (LogTail.ReadNew(Processes.BenchmarkLogPath, ref _benchmarkLogOffset) is { } benchText) AppendRaw(benchText);

        var building = Processes.IsBuilding;
        if (!building) TakeRestartRequest();
        foreach (var zone in DevZone.All)
            SetServerStatus(zone.Kind, DevProcesses.IsZonePortOpen(zone), Processes.OwnZonePid(zone) is not null, building);
        SetServerStatus(ApiStatus, DevProcesses.IsApiPortOpen(), Processes.OwnApiPid is not null, building);
        var database = DevProcesses.IsDatabasePortOpen();
        SetStatus(DatabaseStatus, database ? "çalışıyor" : "KAPALI", database ? Running : Failed);

        var running = HasOwnServer;
        if (Find<Button>("ToggleServer") is { } toggle)
        {
            toggle.Text = running ? "Durdur" : "Başlat";
            toggle.Disabled = building;
        }
        if (Find<Button>("RestartServer") is { } restart) restart.Disabled = building || !running;
        if (Find<Button>("StopPlayers") is { } stop) stop.Disabled = Processes.ClientCount + Processes.BotProcessCount == 0;
    }

    private void SetServerStatus(string name, bool open, bool own, bool building)
    {
        if (open) SetStatus(name, own ? "çalışıyor" : "çalışıyor (dışarıdan)", Running);
        else if (building) SetStatus(name, "derleniyor...", Busy);
        else if (own) SetStatus(name, "açılıyor...", Busy);
        else SetStatus(name, "kapalı", Closed);
    }

    /// <summary>
    /// <c>.dev/restart.request</c>, left when the server code changed (by Claude after a change, or anyone): the
    /// panel's servers, if up, are restarted as with the button (pilots saved, code built). Closed servers are left
    /// alone: F5 builds and starts them anyway.
    /// </summary>
    private void TakeRestartRequest()
    {
        var request = System.IO.Path.Combine(Processes.DevDir, "restart.request");
        if (!System.IO.File.Exists(request)) return;
        System.IO.File.Delete(request);
        if (!HasOwnServer)
        {
            Append("Sunucu kodu değişti; sunucular kapalı, F5'te yeni kodla açılacak.");
            return;
        }
        Append("Sunucu kodu değişti: sunucular yeniden başlatılıyor...");
        OnRestartServer();
    }

    private void Append(string line) => AppendRaw($"[Panel] {line}\n");

    private void AppendRaw(string text)
    {
        if (Find<TextEdit>("Log") is not { } log)
        {
            GD.Print(text.TrimEnd());
            return;
        }
        var all = log.Text + text;
        if (all.Length > MaxLogCharacters) all = all[^MaxLogCharacters..];
        log.Text = all;
        log.ScrollVertical = log.GetLineCount();
    }
}
#endif
