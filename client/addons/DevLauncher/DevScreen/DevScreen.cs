#if TOOLS
using System.Linq;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// The contents of the "Sunucu" screen: a bar with the servers' state and their buttons, always in sight; under it the
/// tabs (servers, players, tools, hangar history); and the log below, its share of the height set by dragging.
/// </summary>
[Tool]
public partial class DevScreen : VBoxContainer
{
    public const string NodeName = "SpaceMmoServerScreen";

    /// <summary>
    /// Raise it when the controls change: a screen built by older code is then built again as soon as the editor
    /// reloads the C# code, without restarting the editor.
    /// </summary>
    public const int CurrentVersion = 2;
    private const string VersionMeta = "screen_version";

    private Label? _state;
    private Button? _toggle;
    private Button? _restart;
    private ServersTab? _servers;
    private PlayersTab? _players;
    private DevLogView? _log;

    private Label State => DevUi.Get(this, ref _state, "State");
    private Button Toggle => DevUi.Get(this, ref _toggle, "ToggleServer");
    private Button Restart => DevUi.Get(this, ref _restart, "RestartServer");
    private PlayersTab Players => DevUi.Get(this, ref _players, "Oyuncular");
    public ServersTab Servers => DevUi.Get(this, ref _servers, "Sunucular");
    public DevLogView Log => DevUi.Get(this, ref _log, "Log");

    public static bool IsCurrent(Control screen) => screen.GetMeta(VersionMeta, 0).AsInt32() == CurrentVersion;

    /// <summary>The buttons call the plugin's methods.</summary>
    public static DevScreen Create(DevLauncherPlugin plugin)
    {
        var screen = new DevScreen
        {
            Name = NodeName,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        screen.SetMeta(VersionMeta, CurrentVersion);

        var bar = new HBoxContainer();
        bar.AddChild(new Label { Name = "State", ThemeTypeVariation = "HeaderSmall", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        bar.AddChild(DevUi.Button("Başlat", plugin, DevLauncherPlugin.MethodName.OnToggleServer,
            "Oyun sunucularını ve hesap API'sini derleyip başlatır; çalışıyorlarsa pilotları kaydedip durdurur. F5 de kapalıysa başlatır.", "ToggleServer"));
        bar.AddChild(DevUi.Button("Yeniden Başlat", plugin, DevLauncherPlugin.MethodName.OnRestartServer,
            "Kodu derler ve sunucuları yeniden açar. Çevrimiçi pilotlar önce kaydedilir.", "RestartServer"));
        screen.AddChild(bar);

        var split = new VSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        var tabs = new TabContainer { CustomMinimumSize = new Vector2(0, 220 * DevUi.Scale) };
        tabs.AddChild(ServersTab.Create());
        tabs.AddChild(PlayersTab.Create(plugin));
        tabs.AddChild(CreateTools(plugin));
        tabs.AddChild(HistoryTab.Create());
        split.AddChild(tabs);
        split.AddChild(DevLogView.Create());
        screen.AddChild(split);
        return screen;
    }

    private static Control CreateTools(DevLauncherPlugin plugin)
    {
        var tools = new GridContainer { Name = "Araçlar", Columns = 2 };
        AddTool("Formasyon Editörü", DevLauncherPlugin.MethodName.OnStartFormationEditor,
            "Dronların dizilimini elle düzenle. Her değişiklik hemen kaydedilir; açık oyun bir saniye içinde gösterir.");
        AddTool("FPS Testi", DevLauncherPlugin.MethodName.OnStartBenchmark,
            "Sunucusuz, kendi penceresinde: 50'den 400'e kadar uçan gemi ve dronları. Yaklaşık 1,5 dakika sürer, sonuçları kayda yazar.");
        return tools;

        void AddTool(string title, StringName method, string about)
        {
            tools.AddChild(DevUi.Button(title, plugin, method));
            tools.AddChild(DevUi.Hint(about));
        }
    }

    public void ShowState(DevSnapshot now, bool crashed)
    {
        Servers.ShowState(now);
        Players.ShowState(now);
        Log.UpdateFollowing();

        var (state, color) = now switch
        {
            { Stopping: true } => ("Sunucular kapanıyor...", DevUi.Busy),
            { Building: true } => ("Sunucular derleniyor...", DevUi.Busy),
            _ when crashed => ("Bir sunucu beklenmedik şekilde kapandı", DevUi.Bad),
            { DatabaseOpen: false } => ("Veritabanı kapalı", DevUi.Bad),
            { AllOpen: true } => ("Sunucular çalışıyor", DevUi.Good),
            { HasOwnServer: true } => ("Sunucular açılıyor...", DevUi.Busy),
            _ => ("Sunucular kapalı", DevUi.Dim),
        };
        State.Text = state;
        State.SelfModulate = color;
        Toggle.Text = now.HasOwnServer ? "Durdur" : "Başlat";
        Toggle.Disabled = now.Building || now.Stopping;
        Restart.Disabled = now.Building || now.Stopping || !now.HasOwnServer;
    }
}
#endif
