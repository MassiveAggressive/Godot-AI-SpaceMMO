#if TOOLS
using System.Linq;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>Adds player windows, test players and load-test bots, and lists the open ones, each with a close button.</summary>
[Tool]
public partial class PlayersTab : VBoxContainer
{
    private const int CloseColumn = 3;

    private Tree? _table;
    private Button? _closeAll;
    private string _shown = "";

    private Tree Table => DevUi.Get(this, ref _table, "PlayerTable");
    private Button CloseAll => DevUi.Get(this, ref _closeAll, "StopPlayers");

    /// <summary>The buttons call the plugin's methods.</summary>
    public static PlayersTab Create(DevLauncherPlugin plugin)
    {
        var tab = new PlayersTab { Name = "Oyuncular" };
        var row = new HBoxContainer();
        row.AddChild(DevUi.Button("+ Oyuncu Penceresi", plugin, DevLauncherPlugin.MethodName.OnAddWindow,
            "Elle kontrol edebileceğin ikinci bir oyun penceresi. Kendi adıyla hesabına kendisi girer."));
        row.AddChild(DevUi.Button("+ Test Oyuncusu", plugin, DevLauncherPlugin.MethodName.OnAddBot,
            "Penceresiz, otomatik pilotla avlanan gerçek bir oyun istemcisi. Kendi adıyla hesabına kendisi girer."));
        row.AddChild(DevUi.Button($"+ {DevLauncherPlugin.BotsPerClick} Yük Botu", plugin, DevLauncherPlugin.MethodName.OnAddLoadBots,
            "Hafif sahte oyuncular: sunucunun kaç oyuncu kaldırdığını ölçmek için. Ölçümler Sunucular sekmesinde."));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(DevUi.Button("Hepsini Kapat", plugin, DevLauncherPlugin.MethodName.OnStopPlayers,
            "Aşağıdaki oyuncuların hepsini kapatır. Sunucular ve F5 ile açılan oyun açık kalır.", "StopPlayers"));
        tab.AddChild(row);

        var table = DevUi.Table("PlayerTable", ("Ad", 160), ("Tür", 180), ("Açık", 110), ("", 40));
        table.Connect(Tree.SignalName.ButtonClicked, new Callable(plugin, DevLauncherPlugin.MethodName.OnClosePlayer));
        tab.AddChild(table);
        return tab;
    }

    public void ShowState(DevSnapshot now)
    {
        var players = now.Processes.Where(process => process.IsPlayer)
            .Select(player => (player.Pid, player.Name, Kind: KindName(player.Kind), Age: DevUi.Since(player.Started))).ToList();
        var shown = string.Join("|", players);
        if (shown == _shown) return;
        _shown = shown;

        CloseAll.Disabled = players.Count == 0;
        Table.Clear();
        var root = Table.CreateItem();
        if (players.Count == 0)
        {
            var empty = Table.CreateItem(root);
            empty.SetText(0, "Açık yok");
            empty.SetCustomColor(0, DevUi.Dim);
            return;
        }
        var close = EditorInterface.Singleton.GetEditorTheme().GetIcon("Close", "EditorIcons");
        foreach (var player in players)
        {
            var row = Table.CreateItem(root);
            row.SetText(0, player.Name);
            row.SetText(1, player.Kind);
            row.SetText(2, player.Age);
            row.AddButton(CloseColumn, close, player.Pid, tooltipText: $"{player.Name} kapansın");
        }
    }

    private static string KindName(string kind) => kind switch
    {
        DevProcesses.WindowKind => "Oyuncu penceresi",
        DevProcesses.TestPlayerKind => "Test oyuncusu",
        _ => $"{DevLauncherPlugin.BotsPerClick} yük botu",
    };
}
#endif
