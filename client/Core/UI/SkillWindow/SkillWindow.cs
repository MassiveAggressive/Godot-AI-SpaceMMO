using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Skills (V). They rise on their own, by use (<see cref="SkillCatalog"/>). On the left every skill as a card, by group:
/// its level, the XP towards the next and what that opens; those not open yet are dimmed with what they wait for. On
/// the right the chosen one: how it is earned, what each level improves and opens, and putting free XP into it. The values change in
/// place (XP comes every second in a fight). Debug builds have buttons for free XP, for taking XP back (out of a skill, out
/// of all of them, or the free XP itself) and for opening every line.
/// </summary>
[GlobalClass]
public partial class SkillWindow : HudWindow
{
    /// <summary>What the test button gives (development servers only).</summary>
    private const int DevGrantXp = 100_000;
    private const float CardWidth = 168;
    private const float CardHeight = 84;
    private static readonly int[] InvestAmounts = [100, 1_000, 10_000, 100_000];

    private static readonly (string Title, SkillGroup[] Groups)[] Sections =
    [
        ("Silahlar ve Savunma", [SkillGroup.Weapons, SkillGroup.Defence]),
        ("Toplama", [SkillGroup.Collecting]),
        ("Madencilik", [SkillGroup.Mining]),
        ("Üretim", [SkillGroup.Industry]),
        ("Gemiler", [SkillGroup.Ships]),
        ("Dronlar ve Pet", [SkillGroup.Drones, SkillGroup.Pet]),
    ];

    private sealed record Card(Button Button, Control Content, TextureRect Lock, Label Level, ProgressBar Bar, Label Progress, Label Next);

    private PlayerHangar _hangar = null!;
    private Label _message = null!;
    private Label _freeXp = null!;
    private readonly Dictionary<SkillType, Card> _cards = new();
    private readonly Label[] _levels = new Label[SkillCatalog.MaxLevel];
    private Label _name = null!;
    private Label _level = null!;
    private ProgressBar _bar = null!;
    private Label _progress = null!;
    private Label _lock = null!;
    private Label _earned = null!;
    private Label _bonusTitle = null!;
    private Label _bonus = null!;
    private AmountPicker _amount = null!;
    private Button _invest = null!;
    private Button? _openLines;
    /// <summary>Test: XP taken back out of the chosen skill (debug builds only).</summary>
    private AmountPicker? _takeAmount;
    private Button? _takeBack;
    private SkillType _selected = SkillType.Laser;

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(column);

        var header = UiKit.Row(8);
        _freeXp = UiKit.Label("", 15, UiStyle.Amber);
        _freeXp.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _freeXp.TooltipText = "Görevlerden kazanılır; açık olan istediğin yeteneğe verilir.";
        _freeXp.MouseFilter = MouseFilterEnum.Pass;
        header.AddChild(_freeXp);
        if (OS.IsDebugBuild())
        {
            header.AddChild(UiKit.Button($"Test: +{DevGrantXp:N0}",
                () => _hangar.Send(HangarActionType.DevGrantXp, DevGrantXp), 28));
            var less = UiKit.Button($"Test: −{DevGrantXp:N0}", () => _hangar.Send(HangarActionType.DevGrantXp, -DevGrantXp), 28);
            less.TooltipText = "Serbest deneyimden siler (en fazla hepsini).";
            header.AddChild(less);
            var takeAll = UiKit.Button("Test: hepsini geri al", () => _hangar.Send(HangarActionType.DevTakeBackXp, 0), 28);
            takeAll.TooltipText = "Bütün yeteneklerin deneyimini (kullanarak kazanılan da) serbest deneyime geri alır.";
            header.AddChild(takeAll);
            _openLines = UiKit.Button("", () =>
            {
                if (_hangar.State is { } state) _hangar.Send(HangarActionType.DevOpenLines, 0, state.Skills.AllLinesOpen ? 0 : 1);
            }, 28);
            header.AddChild(_openLines);
        }
        column.AddChild(header);

        var row = UiKit.Row(10);
        row.SizeFlagsVertical = SizeFlags.ExpandFill;
        var groups = UiKit.Column(6);
        foreach (var (title, members) in Sections)
        {
            groups.AddChild(UiKit.Label(title, 15, UiStyle.Heading));
            var flow = new HFlowContainer();
            flow.AddThemeConstantOverride("h_separation", 6);
            flow.AddThemeConstantOverride("v_separation", 6);
            foreach (var skill in members.SelectMany(SkillCatalog.In)) flow.AddChild(MakeCard(skill));
            groups.AddChild(flow);
        }
        var list = UiKit.Inset(UiKit.Scroll(groups));
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(list);
        row.AddChild(BuildDetail());
        column.AddChild(row);

        _message = UiKit.Label("", 13, UiStyle.Bad);
        _message.CustomMinimumSize = new Vector2(0, 18);
        column.AddChild(_message);
    }

    private Control MakeCard(SkillType skill)
    {
        var button = new Button
        {
            ToggleMode = true,
            ThemeTypeVariation = UiStyle.RowButton,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(CardWidth, CardHeight),
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        button.Pressed += () =>
        {
            _selected = skill;
            _message.Text = "";
            Refresh();
            SuggestAmount();
        };
        var content = UiKit.Column(3);
        content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, 7);
        var head = UiKit.Row(4);
        var name = UiKit.Label(SkillCatalog.Get(skill).Name, 14, UiStyle.Text);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.ClipText = true;
        var padlock = UiKit.Lock(14);
        var level = UiKit.Label("", 14, UiStyle.Amber);
        head.AddChild(name);
        head.AddChild(padlock);
        head.AddChild(level);
        content.AddChild(head);
        var (bar, progress) = UiKit.TextBar(UiStyle.Accent, 14, 10);
        content.AddChild(bar);
        var next = UiKit.Label("", 11, UiStyle.TextDim, wrap: true);
        next.SizeFlagsVertical = SizeFlags.ExpandFill;
        next.VerticalAlignment = VerticalAlignment.Top;
        next.MaxLinesVisible = 2;
        next.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        content.AddChild(next);
        IgnoreMouse(content);
        button.AddChild(content);
        _cards[skill] = new Card(button, content, padlock, level, bar, progress, next);
        return button;
    }

    /// <summary>Presses on what a card shows are the card's.</summary>
    private static void IgnoreMouse(Control control)
    {
        control.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var child in control.GetChildren().OfType<Control>()) IgnoreMouse(child);
    }

    private Control BuildDetail()
    {
        var detail = UiKit.Column(6);
        var head = UiKit.Row(6);
        _name = UiKit.Label("", 19, UiStyle.Heading);
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _level = UiKit.Label("", 15, UiStyle.Amber);
        head.AddChild(_name);
        head.AddChild(_level);
        detail.AddChild(head);
        (_bar, _progress) = UiKit.TextBar(UiStyle.Accent, 18, 12);
        detail.AddChild(_bar);
        _lock = UiKit.Label("", 13, UiStyle.Bad, wrap: true);
        detail.AddChild(_lock);
        detail.AddChild(UiKit.Label("Deneyim kaynağı", 13, UiStyle.TextDim));
        _earned = UiKit.Label("", 13, UiStyle.Text, wrap: true);
        detail.AddChild(_earned);
        _bonusTitle = UiKit.Label("Her seviye", 13, UiStyle.TextDim);
        detail.AddChild(_bonusTitle);
        _bonus = UiKit.Label("", 13, UiStyle.Text, wrap: true);
        detail.AddChild(_bonus);
        detail.AddChild(UiKit.Label("Seviyeler", 13, UiStyle.TextDim));
        for (var i = 0; i < _levels.Length; i++)
        {
            _levels[i] = UiKit.Label("", 13, UiStyle.TextDim, wrap: true);
            detail.AddChild(_levels[i]);
        }

        var side = UiKit.Column(6);
        side.AddChild(UiKit.Scroll(detail));
        side.AddChild(UiKit.Label("Serbest deneyim ver", 13, UiStyle.TextDim));
        var give = UiKit.Row(6);
        _amount = new AmountPicker { Presets = InvestAmounts, UpToMax = true, Max = 0, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _amount.AmountChanged += _ => UpdateInvest();
        _amount.TextChanged += _ => UpdateInvest();
        _invest = UiKit.Button("Ver", () =>
        {
            _message.Text = "";
            _hangar.Invest(_selected, _amount.Current());
        }, 30);
        _invest.CustomMinimumSize = new Vector2(80, 30);
        give.AddChild(_amount);
        give.AddChild(_invest);
        side.AddChild(give);
        if (OS.IsDebugBuild()) side.AddChild(BuildTakeBack());
        var panel = UiKit.Inset(side, 10);
        panel.CustomMinimumSize = new Vector2(270, 0);
        return panel;
    }

    /// <summary>Test: the chosen skill's XP goes back into the free XP (only development servers take it).</summary>
    private Control BuildTakeBack()
    {
        var column = UiKit.Column(6);
        column.AddChild(UiKit.Label("Test: verilen deneyimi geri al", 13, UiStyle.TextDim));
        var take = UiKit.Row(6);
        _takeAmount = new AmountPicker { Presets = InvestAmounts, UpToMax = true, Max = 0, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _takeAmount.AmountChanged += _ => UpdateInvest();
        _takeAmount.TextChanged += _ => UpdateInvest();
        _takeBack = UiKit.Button("Geri Al", () =>
        {
            _message.Text = "";
            _hangar.Send(HangarActionType.DevTakeBackXp, (int)_selected, _takeAmount.Current());
        }, 30);
        _takeBack.CustomMinimumSize = new Vector2(80, 30);
        take.AddChild(_takeAmount);
        take.AddChild(_takeBack);
        column.AddChild(take);
        return column;
    }

    public void Setup(PlayerHangar hangar)
    {
        _hangar = hangar;
        _hangar.Changed += OnHangarChanged;
        _hangar.Refused += ShowMessage;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is null) return;
        _hangar.Changed -= OnHangarChanged;
        _hangar.Refused -= ShowMessage;
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        Refresh();
        SuggestAmount();
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    /// <summary>What still keeps a skill from learning (null: nothing).</summary>
    private static string? LockOf(SkillState skills, SkillType skill)
    {
        if (Requirements.CanLearn(skills, skill)) return null;
        var stats = SkillCatalog.Get(skill);
        if (!skills.IsOpen(stats.Line)) return $"{Requirements.LineName(stats.Line)} henüz açılmadı";
        return UiKit.LockText(skills, Requirements.For(skill));
    }

    /// <summary>The <see cref="PlayerHangar.Version"/> the window was filled for, and the XP it shows.</summary>
    private int _shownVersion = -1;
    private readonly Dictionary<SkillType, double> _shownXp = new();

    /// <summary>
    /// In a fight XP comes every second: then only the bars of the skills that earned some move. All of it is written
    /// again when a level or something the pilot owns changed.
    /// </summary>
    private void OnHangarChanged()
    {
        if (!Visible || _hangar.State is not { } state) return;
        if (_hangar.Version != _shownVersion)
        {
            Refresh();
            return;
        }
        var skills = state.Skills;
        foreach (var (skill, card) in _cards)
        {
            if (_shownXp.GetValueOrDefault(skill) == skills.XpIn(skill)) continue;
            _shownXp[skill] = skills.XpIn(skill);
            ShowProgress(card.Bar, card.Progress, skills, skill);
            if (skill != _selected) continue;
            ShowProgress(_bar, _progress, skills, skill);
            FillAmounts(skills, LockOf(skills, skill));
        }
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        _shownVersion = _hangar.Version;
        var skills = state.Skills;
        _freeXp.Text = $"Serbest deneyim: {Math.Floor(skills.FreeXp):N0}";
        if (_openLines is not null)
            _openLines.Text = skills.AllLinesOpen ? "Test: kapalı hatları kapat" : "Test: bütün hatları aç";
        foreach (var (skill, card) in _cards)
        {
            var locked = LockOf(skills, skill);
            var level = skills.Level(skill);
            card.Button.SetPressedNoSignal(skill == _selected);
            card.Lock.Visible = locked is not null;
            card.Content.Modulate = locked is null ? Colors.White : new Color(1, 1, 1, 0.5f);
            card.Level.Text = level.ToString();
            _shownXp[skill] = skills.XpIn(skill);
            ShowProgress(card.Bar, card.Progress, skills, skill);
            card.Next.Text = locked ?? NextText(skill, level);
        }
        FillDetail(skills);
    }

    private static string NextText(SkillType skill, int level)
    {
        for (var next = level + 1; next <= SkillCatalog.MaxLevel; next++)
            if (Requirements.Unlocks(skill, next) is { Count: > 0 } opens)
                return $"{next}: {string.Join(", ", opens)}";
        return SkillBonuses.Text(skill, Math.Max(level, 1));
    }

    /// <summary>XP in all against what the next level asks; the bar shows the way from the level reached.</summary>
    private static void ShowProgress(ProgressBar bar, Label text, SkillState skills, SkillType skill)
    {
        var level = skills.Level(skill);
        if (level >= SkillCatalog.MaxLevel)
        {
            UiKit.SetBar(bar, 1, 1);
            text.Text = "En yüksek seviye";
            return;
        }
        var xp = skills.XpIn(skill);
        var from = SkillCatalog.XpFor(skill, level);
        var to = SkillCatalog.XpFor(skill, level + 1);
        UiKit.SetBar(bar, xp - from, to - from);
        text.Text = $"{Math.Floor(xp):N0} / {to:N0}";
    }

    private void FillDetail(SkillState skills)
    {
        var stats = SkillCatalog.Get(_selected);
        var level = skills.Level(_selected);
        var locked = LockOf(skills, _selected);
        _name.Text = stats.Name;
        _level.Text = $"{level} / {SkillCatalog.MaxLevel}";
        ShowProgress(_bar, _progress, skills, _selected);
        _lock.Text = locked is null ? "" : $"{locked}.";
        _lock.Visible = locked is not null;
        _earned.Text = stats.Earned;
        var bonus = SkillBonuses.Text(_selected);
        _bonusTitle.Visible = _bonus.Visible = bonus.Length > 0;
        _bonus.Text = level == 0 ? bonus : $"{bonus}\nŞimdi: {SkillBonuses.Text(_selected, level)}";
        for (var i = 0; i < _levels.Length; i++)
        {
            var opens = Requirements.Unlocks(_selected, i + 1);
            var reached = level > i;
            _levels[i].Text = $"{(reached ? "✔" : $"{i + 1}.")}  {SkillCatalog.XpFor(_selected, i + 1):N0} deneyim" +
                              (opens.Count > 0 ? $"\n      {string.Join(", ", opens)}" : "");
            _levels[i].AddThemeColorOverride("font_color", reached ? UiStyle.Good : level == i ? UiStyle.Text : UiStyle.TextDim);
        }

        FillAmounts(skills, locked);
    }

    /// <summary>How much XP can be given to the chosen skill, or (test) taken back.</summary>
    private void FillAmounts(SkillState skills, string? locked)
    {
        var needed = SkillCatalog.XpFor(_selected, SkillCatalog.MaxLevel) - skills.XpIn(_selected);
        var had = _amount.Max > 0;
        _amount.Max = locked is null ? (int)Math.Min(Math.Floor(skills.FreeXp), Math.Ceiling(needed)) : 0;
        if (!had && _amount.Max > 0) SuggestAmount(); // free XP came in, or the skill opened, while it was shown
        if (_takeAmount is not null)
        {
            var hadXp = _takeAmount.Max > 0;
            _takeAmount.Max = (int)Math.Ceiling(skills.XpIn(_selected));
            if (!hadXp) _takeAmount.Value = _takeAmount.Max;
        }
        UpdateInvest();
    }

    /// <summary>Offers what the next level still needs (or all the free XP there is).</summary>
    private void SuggestAmount()
    {
        if (_hangar?.State is not { } state) return;
        var next = Math.Min(state.Skills.Level(_selected) + 1, SkillCatalog.MaxLevel);
        _amount.Value = (int)Math.Ceiling(SkillCatalog.XpFor(_selected, next) - state.Skills.XpIn(_selected));
        if (_takeAmount is not null) _takeAmount.Value = _takeAmount.Max; // all of it
    }

    private void UpdateInvest()
    {
        _amount.Disabled = _amount.Max <= 0;
        _invest.Disabled = _amount.Current() <= 0;
        if (_takeAmount is null || _takeBack is null) return;
        _takeAmount.Disabled = _takeAmount.Max <= 0;
        _takeBack.Disabled = _takeAmount.Current() <= 0;
    }
}
