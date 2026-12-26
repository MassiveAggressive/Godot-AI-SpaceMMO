#if TOOLS
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// A pilot's hangar copies in a table (from the account API, <see cref="HangarHistoryClient"/>); the chosen one can be
/// put back after a confirmation.
/// </summary>
[Tool]
public partial class HistoryTab : VBoxContainer
{
    private const string About =
        "Pilotun envanteri, sahip olunanlar her değiştiğinde önceki hâliyle saklanır: son 20 kopya, 30 gün boyunca her " +
        "günün sonuncusu. Bozulan bir kaydı buradan eski hâline döndürebilirsin. Sunucular açık, pilot oyundan çıkmış olmalı.";

    private LineEdit? _pilot;
    private Tree? _table;
    private Button? _restore;
    private Label? _message;
    private ConfirmationDialog? _confirm;
    /// <summary>The pilot whose copies are listed; the field may hold another name by now.</summary>
    private string _listed = "";

    private LineEdit Pilot => DevUi.Get(this, ref _pilot, "HistoryPilot");
    private Tree Table => DevUi.Get(this, ref _table, "HistoryTable");
    private Button Restore => DevUi.Get(this, ref _restore, "HistoryRestore");
    private Label Message => DevUi.Get(this, ref _message, "HistoryMessage");
    private ConfirmationDialog Confirm => DevUi.Get(this, ref _confirm, "HistoryConfirm");

    public static HistoryTab Create()
    {
        var tab = new HistoryTab { Name = "Envanter Geçmişi" };
        var row = new HBoxContainer();
        var pilot = new LineEdit
        {
            Name = "HistoryPilot",
            PlaceholderText = "Pilot adı",
            CustomMinimumSize = new Vector2(200 * DevUi.Scale, 0),
        };
        pilot.Connect(LineEdit.SignalName.TextSubmitted, new Callable(tab, MethodName.OnPilotEntered));
        row.AddChild(pilot);
        row.AddChild(DevUi.Button("Kopyaları Göster", tab, MethodName.OnShow));
        var restore = DevUi.Button("Seçileni Geri Yükle", tab, MethodName.OnRestore,
            "Seçilen kopyayı pilotun envanterine ve kredisine geri koyar. Değiştirilen hâl de geçmişe kopyalanır, " +
            "yani geri yükleme de geri alınabilir.", "HistoryRestore");
        restore.Disabled = true;
        row.AddChild(restore);
        tab.AddChild(row);

        var message = DevUi.Hint(About);
        message.Name = "HistoryMessage";
        tab.AddChild(message);

        var table = DevUi.Table("HistoryTable", ("Kopya", 90), ("Zaman", 170), ("Neden", 190), ("Sunucu", 90), ("İçindekiler", 200));
        table.Connect(Tree.SignalName.ItemSelected, new Callable(tab, MethodName.OnSelected));
        tab.AddChild(table);

        var confirm = new ConfirmationDialog
        {
            Name = "HistoryConfirm",
            Title = "Geri yükle",
            OkButtonText = "Geri Yükle",
            CancelButtonText = "Vazgeç",
        };
        confirm.Connect(AcceptDialog.SignalName.Confirmed, new Callable(tab, MethodName.OnRestoreConfirmed));
        tab.AddChild(confirm);
        return tab;
    }

    public void OnPilotEntered(string _) => OnShow();

    public void OnShow()
    {
        var pilot = Pilot.Text.Trim();
        if (pilot.Length == 0)
        {
            Message.Text = "Önce pilot adını yaz.";
            return;
        }
        ShowCopies(pilot);
    }

    public void OnSelected() => Restore.Disabled = SelectedCopy is null;

    public void OnRestore()
    {
        if (SelectedCopy is not { } id) return;
        Confirm.DialogText = $"{_listed} pilotunun envanteri ve kredisi #{id} numaralı kopyadaki hâline dönsün mü?\n" +
                             "Şimdiki hâli de geçmişe kopyalanır.";
        Confirm.PopupCentered();
    }

    public void OnRestoreConfirmed()
    {
        if (SelectedCopy is not { } id) return;
        var answer = HangarHistoryClient.Restore(_listed, id);
        ShowCopies(_listed);
        Message.Text = answer;
    }

    /// <summary>The number of the chosen copy; null for none or for the hangar as it is now.</summary>
    private long? SelectedCopy =>
        Table.GetSelected() is { } row && long.TryParse(row.GetText(0).TrimStart('#'), out var id) ? id : null;

    private void ShowCopies(string pilot)
    {
        _listed = pilot;
        Restore.Disabled = true;
        Table.Clear();
        var root = Table.CreateItem();
        var lines = HangarHistoryClient.List(pilot).Split('\n').Select(line => line.TrimEnd()).ToList();
        foreach (var line in lines)
            if (CopyLine().Match(line) is { Success: true } copy)
                AddRow(root, [.. copy.Groups.Values.Skip(1).Select(group => group.Value)]);
            else if (CurrentLine().Match(line) is { Success: true } current)
                AddRow(root, "şimdiki", "", "", "", current.Groups[1].Value);
        // What is not a row is what the API has to say: how many copies, or why there are none.
        Message.Text = root.GetChildCount() > 0 ? lines[0].Split(" (")[0] + "." : string.Join("\n", lines);
    }

    private void AddRow(TreeItem root, params string[] cells)
    {
        var row = Table.CreateItem(root);
        for (var column = 0; column < cells.Length; column++) row.SetText(column, cells[column]);
    }

    // The lines of HangarHistoryEndpoints.List: "#12  2026-12-26 21:04:11  kayıt öncesi  zone-a  s16  3 gemi, ..."
    [GeneratedRegex(@"^\s*(#\d+)\s+(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\s+(.+?)\s+(\S+)\s+(s\d+ .*|boş.*|okunamıyor)$")]
    private static partial Regex CopyLine();

    [GeneratedRegex(@"^\s*şimdiki\s+(.*)$")]
    private static partial Regex CurrentLine();
}
#endif
