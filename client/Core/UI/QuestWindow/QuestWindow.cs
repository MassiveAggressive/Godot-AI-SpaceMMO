using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Quests (Q): every quest (<see cref="QuestCatalog"/>) as a card: what it asks, its reward, and once taken its
/// progress. "Kabul Et" takes it (at most <see cref="QuestCatalog.MaxActive"/> at once), "Vazgeç" gives it up, "Ödülü
/// Al" collects the reward once the target is reached; a quest is paid once.
/// </summary>
[GlobalClass]
public partial class QuestWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;

    private PlayerHangar _hangar = null!;
    private System.Func<bool> _atStation = () => false;
    private bool _shownAtStation;
    private double _untilRefresh;
    private Label _summary = null!;
    private Label _message = null!;
    private readonly Dictionary<int, Card> _cards = new();

    private sealed record Card(Label State, ProgressBar Bar, Label Progress, Button Main, Button Abandon);

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(column);
        _summary = UiKit.Label("", 13, UiStyle.TextDim);
        column.AddChild(_summary);

        var list = UiKit.Column(8);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (var quest in QuestCatalog.All) list.AddChild(MakeCard(quest));
        var scroll = UiKit.Scroll(list);
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(scroll);
        column.SizeFlagsVertical = SizeFlags.ExpandFill;

        _message = UiKit.Label("", 13, UiStyle.Bad, wrap: true);
        column.AddChild(_message);
    }

    private Control MakeCard(QuestDefinition quest)
    {
        var card = UiKit.Column(4);
        var head = UiKit.Row(8);
        var title = UiKit.Label(quest.Title, 16, UiStyle.Heading);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var state = UiKit.Label("", 12, UiStyle.TextDim);
        head.AddChild(title);
        head.AddChild(state);
        card.AddChild(head);
        card.AddChild(UiKit.Label(quest.Description, 13, UiStyle.Text, wrap: true));
        card.AddChild(UiKit.Label("Ödül: " + RewardText(quest.Reward), 13, UiStyle.Amber, wrap: true));

        var (bar, progress) = UiKit.TextBar(UiStyle.Accent, 16);
        bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        card.AddChild(bar);

        var buttons = UiKit.Row(6);
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var abandon = UiKit.Button("Vazgeç", () => Act(() => _hangar.AbandonQuest(quest.Id)), 30);
        var main = UiKit.Button("", () => OnMainPressed(quest.Id), 30);
        main.CustomMinimumSize = new Vector2(120, 30);
        buttons.AddChild(abandon);
        buttons.AddChild(main);
        card.AddChild(buttons);

        _cards[quest.Id] = new Card(state, bar, progress, main, abandon);
        var inset = UiKit.Inset(card, 10);
        inset.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return inset;
    }

    /// <summary>"2.000 kredi · 1.000 XP · 1 Savaş puanı".</summary>
    public static string RewardText(QuestReward reward)
    {
        var parts = new List<string>();
        if (reward.Credits > 0) parts.Add(UiKit.Money(reward.Credits, Currency.Credits));
        if (reward.Xp > 0) parts.Add($"{reward.Xp:N0} XP");
        if (reward.Eter > 0) parts.Add(UiKit.Money(reward.Eter, Currency.Eter));
        if (reward is { Tree: { } tree, SkillPoints: > 0 })
            parts.Add($"{reward.SkillPoints} {SkillCatalog.TreeName(tree)} puanı");
        return string.Join(" · ", parts);
    }

    public void Setup(PlayerHangar hangar, System.Func<bool> atStation)
    {
        _hangar = hangar;
        _atStation = atStation;
        _hangar.Changed += Refresh;
        _hangar.Refused += ShowMessage;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is null) return;
        _hangar.Changed -= Refresh;
        _hangar.Refused -= ShowMessage;
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        Refresh();
    }

    public override void _Process(double delta)
    {
        // Quests are taken only at a station: the accept buttons follow the ship coming and going.
        if (!Visible) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        if (_atStation() != _shownAtStation) Refresh();
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    private void Act(System.Action action)
    {
        _message.Text = "";
        action();
    }

    private void OnMainPressed(int id)
    {
        if (_hangar?.State is not { } state) return;
        if (state.Quests.IsComplete(id)) Act(() => _hangar.ClaimQuest(id));
        else if (!state.Quests.IsActive(id) && !state.Quests.IsDone(id)) Act(() => _hangar.AcceptQuest(id));
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        var quests = state.Quests;
        var full = quests.Active.Count >= QuestCatalog.MaxActive;
        _shownAtStation = _atStation();
        _summary.Text = $"Alınan görevler: {quests.Active.Count} / {QuestCatalog.MaxActive}   ·   Tamamlanan: {quests.Done.Count} / {QuestCatalog.All.Count}"
                        + (_shownAtStation ? "" : "\nGörev almak için bir istasyona git.");
        foreach (var quest in QuestCatalog.All)
        {
            var card = _cards[quest.Id];
            var active = quests.IsActive(quest.Id);
            var done = quests.IsDone(quest.Id);
            var complete = quests.IsComplete(quest.Id);
            var progress = done ? quest.Target : quests.ProgressOf(quest.Id);
            card.Bar.Visible = active || done;
            UiKit.SetBar(card.Bar, progress, quest.Target);
            card.Progress.Text = $"{progress:N0} / {quest.Target:N0}";
            card.State.Text = done ? "Bitti" : complete ? "Tamamlandı!" : active ? "Sürüyor" : "";
            card.State.AddThemeColorOverride("font_color", complete || done ? UiStyle.Good : UiStyle.TextDim);
            card.Abandon.Visible = active && !complete;
            card.Main.Visible = !done;
            card.Main.Text = complete ? "Ödülü Al" : active ? "Sürüyor" : "Kabul Et";
            card.Main.Disabled = active && !complete || !active && (full || !_shownAtStation);
            card.Main.TooltipText = active ? ""
                : !_shownAtStation ? "Görevler yalnızca istasyonlarda alınır."
                : full ? $"En fazla {QuestCatalog.MaxActive} görev birden alınır." : "";
        }
    }
}
