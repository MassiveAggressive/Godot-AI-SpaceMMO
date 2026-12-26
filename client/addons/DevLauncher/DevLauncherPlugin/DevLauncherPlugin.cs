#if TOOLS
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// Editor panel for testing without a terminal: starts the local servers, the zone server and the account API (also
/// automatically when the game is run with F5), adds test players, extra game windows and load-test bots, and shows
/// the server, API and bot logs. Test players log in by themselves with accounts named after them.
/// <para>
/// Survives the editor's C# reload after each build: that reload keeps this node and its plain fields, but plain
/// C# objects in fields are lost. So the process manager is recreated on demand (its state is in a file), the
/// log offset is a plain number, UI controls are found again by name if their fields come back empty, and buttons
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
    private const string PanelName = "SpaceMmoDevLauncherPanel";
    private const int BotsPerClick = 100;

    private EditorDock? _dock;
    private Label? _status;
    private CheckBox? _autoStart;
    private CheckBox? _windowed;
    private TextEdit? _log;
    private DevProcesses? _processes;
    private long _logOffset;
    private long _zoneBLogOffset;
    private long _botLogOffset;
    private long _apiLogOffset;
    private long _benchmarkLogOffset;
    private double _untilRefresh;
    private int _botNumber;
    private int _windowNumber;
    private int _travellerNumber;

    private DevProcesses Processes => _processes ??= new DevProcesses();

    public override void _EnterTree()
    {
        _dock = new EditorDock
        {
            Title = "Sunucu",
            DefaultSlot = EditorDock.DockSlot.Bottom,
            AvailableLayouts = EditorDock.DockLayout.All,
        };
        _dock.AddChild(BuildPanel());
        AddDock(_dock);
        Refresh();
        RunGameInOwnWindowOnce();
        GD.Print("[DevLauncher] Sunucu paneli hazır (alt panel: Sunucu).");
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
        if (!EnsureUi()) return;
        RemoveDock(_dock!);
        _dock!.QueueFree();
        _dock = null;
        _status = null;
        _autoStart = null;
        _windowed = null;
        _log = null;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            Processes.StopAll();
    }

    /// <summary>Called before the game runs (F5 and friends): makes sure a server is there to connect to.</summary>
    public override bool _Build()
    {
        var autoStart = !EnsureUi() || _autoStart!.ButtonPressed;
        if (!autoStart || DevProcesses.AreServersUp() || Processes.IsBuilding) return true;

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

    public void OnStartServer() => Append(Processes.StartServer(wait: false));

    public void OnStopServer() => Append(Processes.StopServer());

    public void OnRestartServer()
    {
        Append(Processes.StopServer());
        Append(Processes.StartServer(wait: false));
    }

    public void OnAddBot()
    {
        var headless = !EnsureUi() || !_windowed!.ButtonPressed;
        Append(Processes.StartClient($"Test{++_botNumber}", headless, autopilot: true));
    }

    /// <summary>A test player that warps from planet to planet and through the portals instead of hunting (watch it change maps and servers).</summary>
    public void OnAddTraveller()
    {
        var headless = !EnsureUi() || !_windowed!.ButtonPressed;
        Append(Processes.StartClient($"Gezgin{++_travellerNumber}", headless, autopilot: true, travel: true));
    }

    public void OnAddWindow() =>
        Append(Processes.StartClient($"Pilot{++_windowNumber + 1}", headless: false, autopilot: false));

    public void OnStopClients() => Append(Processes.StopClients());

    public void OnStopAll()
    {
        Processes.StopAll();
        Append("Sunucular ve tüm istemciler kapatıldı.");
    }

    public void OnAddLoadBots() => Append(Processes.StartBots(BotsPerClick));

    public void OnStopLoadBots() => Append(Processes.StopBots());

    public void OnStartBenchmark() => Append(Processes.StartBenchmark());

    public void OnStartFormationEditor() => Append(Processes.StartFormationEditor());

    /// <summary>Lists the hangar copies of the pilot named in the history row (newest first) into the log.</summary>
    public void OnShowHangarHistory()
    {
        if (HistoryField("HistoryPilot") is not { } pilot) return;
        Append(HangarHistoryClient.List(pilot));
    }

    /// <summary>Puts back the copy numbered in the history row (the pilot must be out of the game).</summary>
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

    /// <summary>The text of a history row field, or null (and a hint in the log) if it is empty.</summary>
    private string? HistoryField(string name)
    {
        var text = EnsureUi() ? (_dock!.FindChild(name, true, false) as LineEdit)?.Text.Trim() : null;
        if (!string.IsNullOrEmpty(text)) return text;
        Append(name == "HistoryPilot" ? "Kayıt geçmişi için pilot adını yaz." : "Geri yüklenecek kopyanın numarasını yaz.");
        return null;
    }

    public void OnClearLog()
    {
        if (EnsureUi()) _log!.Text = "";
    }

    // ---- UI ----

    private Control BuildPanel()
    {
        var root = new VBoxContainer { Name = PanelName, CustomMinimumSize = new Vector2(0, 220) };

        _status = new Label { Name = "Status" };
        root.AddChild(_status);

        var serverRow = new HBoxContainer();
        serverRow.AddChild(MakeButton("Sunucuyu Başlat", MethodName.OnStartServer, "Oyun sunucularını (A: Aurelia, Noktis, Kesişim; B: Ferrum) ve hesap API'sini derleyip başlatır."));
        serverRow.AddChild(MakeButton("Yeniden Başlat", MethodName.OnRestartServer, "Kodu derler ve sunucuları yeniden açar. Çevrimiçi pilotlar önce kaydedilir."));
        serverRow.AddChild(MakeButton("Durdur", MethodName.OnStopServer));
        _autoStart = new CheckBox
        {
            Name = "AutoStart",
            Text = "F5'te sunucuları başlat",
            ButtonPressed = true,
            TooltipText = "Oyunu çalıştırırken sunucu kapalıysa önce onu derleyip başlatır.",
        };
        serverRow.AddChild(_autoStart);
        root.AddChild(serverRow);

        var clientRow = new HBoxContainer();
        clientRow.AddChild(MakeButton("+ Test Oyuncusu", MethodName.OnAddBot, "Oyunun kendisini penceresiz açıp otomatik pilotla dolaştırır: ağ üzerinden bağlanan gerçek bir oyuncu gibi. Kendi adıyla hesabına kendisi girer (yoksa açar). Düşman NPC'ler bunlardan farklıdır, sunucunun içinde çalışır."));
        clientRow.AddChild(MakeButton("+ Gezgin", MethodName.OnAddTraveller, "Gezegenden gezegene warp yapan bir test oyuncusu: sistemin gezegenlerini gezer, sonra portaldan sıradaki sisteme geçer, Ferrum'a giderken sunucu değiştirir. Pencereli kutusu işaretliyse onu izleyebilirsin."));
        _windowed = new CheckBox { Name = "Windowed", Text = "Pencereli", TooltipText = "Test oyuncusu kendi oyun penceresiyle açılsın." };
        clientRow.AddChild(_windowed);
        clientRow.AddChild(MakeButton("+ Oyuncu Penceresi", MethodName.OnAddWindow, "Elle kontrol edebileceğin ikinci bir oyun penceresi. Kendi adıyla hesabına kendisi girer."));
        clientRow.AddChild(MakeButton("İstemcileri Kapat", MethodName.OnStopClients));
        clientRow.AddChild(MakeButton("Hepsini Kapat", MethodName.OnStopAll));
        clientRow.AddChild(MakeButton("Kaydı Temizle", MethodName.OnClearLog));
        root.AddChild(clientRow);

        var loadRow = new HBoxContainer();
        loadRow.AddChild(MakeButton($"+{BotsPerClick} Yük Botu", MethodName.OnAddLoadBots,
            "Godot'suz, hafif sahte oyuncular: sunucuya gerçek protokolle bağlanır, haritada dolaşır, bir kısmı NPC avlar. " +
            "Sunucunun kaç oyuncu kaldırdığını ölçmek için. Sunucu her 10 sn'de tick süresi, işlemci, bellek ve bant genişliğini kayda yazar."));
        loadRow.AddChild(MakeButton("Yük Botlarını Kapat", MethodName.OnStopLoadBots));
        loadRow.AddChild(MakeButton("FPS Testi (Dronlar)", MethodName.OnStartBenchmark,
            "Sunucusuz, kendi penceresinde: aşama aşama 50'den 400'e kadar uçan gemi, her birinde 10 dron (dronsuz, " +
            "Kıvılcım ve Nöbetçi karşılaştırmalı). V-Sync kapalı ölçer; ortalama FPS, %1 en kötü FPS ve çizim çağrılarını buraya yazar."));
        loadRow.AddChild(MakeButton("Formasyon Editörü", MethodName.OnStartFormationEditor,
            "Dronların dizilimini elle düzenle: formasyonu ve dron sayısını seç, dronları sürükle ya da koordinat yaz. " +
            "Her değişiklik Assets/Formations/FormationLayouts.json'a hemen kaydedilir; açık oyun bir saniye içinde gösterir."));
        root.AddChild(loadRow);

        var historyRow = new HBoxContainer();
        historyRow.AddChild(new Label
        {
            Text = "Kayıt geçmişi:",
            TooltipText = "Pilotun envanteri (gemiler, eşyalar, dronlar, pet...) sahip olunanlar her değiştiğinde önceki hâliyle saklanır: " +
                          "son 20 kopya, 30 gün boyunca her günün sonuncusu. Bozulan bir kaydı buradan eski hâline döndürebilirsin.",
            MouseFilter = Control.MouseFilterEnum.Pass,
        });
        historyRow.AddChild(new LineEdit { Name = "HistoryPilot", PlaceholderText = "Pilot adı", CustomMinimumSize = new Vector2(140, 0) });
        historyRow.AddChild(MakeButton("Geçmişi Göster", MethodName.OnShowHangarHistory,
            "Pilotun kayıtlı kopyalarını en yenisi üstte kayda yazar: ne zaman, neden alındığı ve içindekiler. Sunucular açık olmalı."));
        historyRow.AddChild(new LineEdit { Name = "HistoryCopy", PlaceholderText = "Kopya no", CustomMinimumSize = new Vector2(90, 0) });
        historyRow.AddChild(MakeButton("Geri Yükle", MethodName.OnRestoreHangar,
            "Numarası yazılan kopyayı pilotun envanterine (ve kredisine) geri koyar. Pilot oyundaysa yapılmaz. " +
            "Değiştirilen hâl de geçmişe kopyalanır, yani geri yükleme de geri alınabilir."));
        root.AddChild(historyRow);

        _log = new TextEdit
        {
            Name = "Log",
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

    /// <summary>
    /// Makes sure the control fields point at the panel. After a C# reload they may come back empty while the panel
    /// is still in the editor, so it is looked up by name. Returns false if there is no panel.
    /// </summary>
    private bool EnsureUi()
    {
        if (IsValid(_status) && IsValid(_autoStart) && IsValid(_windowed) && IsValid(_log) && IsValid(_dock))
            return true;

        if (EditorInterface.Singleton.GetBaseControl().FindChild(PanelName, true, false) is not Control panel)
            return false;

        _dock = panel.GetParent() as EditorDock;
        _status = panel.GetNodeOrNull<Label>("Status");
        _autoStart = panel.FindChild("AutoStart", true, false) as CheckBox;
        _windowed = panel.FindChild("Windowed", true, false) as CheckBox;
        _log = panel.GetNodeOrNull<TextEdit>("Log");
        return IsValid(_status) && IsValid(_autoStart) && IsValid(_windowed) && IsValid(_log) && IsValid(_dock);
    }

    private static bool IsValid(GodotObject? node) => node is not null && IsInstanceValid(node);

    private void Refresh()
    {
        if (!EnsureUi()) return;

        if (Processes.PollBuild() is { } buildResult) Append(buildResult);
        if (LogTail.ReadNew(Processes.ZoneLogPath(DevZone.All[0]), ref _logOffset) is { } text) AppendRaw(text);
        if (LogTail.ReadNew(Processes.ZoneLogPath(DevZone.All[1]), ref _zoneBLogOffset) is { } zoneBText) AppendRaw(zoneBText);
        if (LogTail.ReadNew(Processes.BotsLogPath, ref _botLogOffset) is { } botText) AppendRaw(botText);
        if (LogTail.ReadNew(Processes.ApiLogPath, ref _apiLogOffset) is { } apiText) AppendRaw(apiText);
        if (LogTail.ReadNew(Processes.BenchmarkLogPath, ref _benchmarkLogOffset) is { } benchText) AppendRaw(benchText);

        var building = Processes.IsBuilding;
        if (!building) TakeRestartRequest();
        var zones = string.Join(", ", DevZone.All.Select(zone => DevProcesses.IsZonePortOpen(zone)
            ? Processes.OwnZonePid(zone) is { } pid ? $"{zone.Name} çalışıyor (PID {pid})" : $"{zone.Name} çalışıyor (dışarıdan)"
            : building ? $"{zone.Name} derleniyor..." : $"{zone.Name} kapalı"));
        var api = DevProcesses.IsApiPortOpen() ? "çalışıyor" : building ? "derleniyor..." : "kapalı";
        var database = DevProcesses.IsDatabasePortOpen() ? "çalışıyor" : "KAPALI";
        _status!.Text = $"Oyun sunucuları: {zones}   |   Hesap API: {api}   |   Veritabanı: {database}   |   " +
                        $"Ek istemciler: {Processes.ClientCount}   |   Yük botu süreçleri: {Processes.BotProcessCount}";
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
        if (!DevZone.All.Any(zone => Processes.OwnZonePid(zone) is not null) && Processes.OwnApiPid is null)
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
        if (!EnsureUi())
        {
            GD.Print(text.TrimEnd());
            return;
        }
        var all = _log!.Text + text;
        if (all.Length > MaxLogCharacters) all = all[^MaxLogCharacters..];
        _log.Text = all;
        _log.ScrollVertical = _log.GetLineCount();
    }
}
#endif
