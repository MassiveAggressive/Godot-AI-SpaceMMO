using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Planlar" tab of the production window: on the left the blueprints the pilot has, on the right the chosen one. An
/// original is researched there (parts and time, by as many levels as set) and copied; a copy tells what it is still good
/// for and can be thrown away, which asks for a second press.
/// </summary>
[GlobalClass]
public partial class IndustryPlansPanel : HBoxContainer
{
    private static readonly int[] Steps = [1, 2, 5, 10];

    private PlayerHangar _hangar = null!;
    /// <summary>The chosen blueprint's id (0: none).</summary>
    private int _selected;
    private bool _askedDiscard;
    /// <summary>The blueprints listed and where they are.</summary>
    private string _shownPlaces = "";

    private VBoxContainer _list = null!;
    private Label _empty = null!;
    private Control _detail = null!;
    private readonly Dictionary<int, (Button Button, Label Note)> _entries = new();

    private TextureRect _icon = null!;
    private Label _name = null!;
    private Label _kind = null!;
    private Control _original = null!;
    private Control _copy = null!;
    private Label _copyText = null!;
    private Button _discard = null!;
    private Label _why = null!;
    private StudyRow _material = null!;
    private StudyRow _time = null!;
    private AmountPicker _runs = null!;
    private AmountPicker _copies = null!;
    private Label _copyCost = null!;
    private Button _copyStart = null!;

    private sealed record StudyRow(JobKind Kind, ProgressBar Bar, Label Level, AmountPicker Levels, Label Cost, Button Start);

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 10);
        var side = UiKit.Column(2);
        _list = UiKit.Column(2);
        side.AddChild(_list);
        _empty = UiKit.Label("Henüz planın yok. Özgün planlar Üret sekmesinden alınır, kopyalar boss, uber ve korsanlardan düşer.", 12, UiStyle.TextDim, wrap: true);
        _empty.CustomMinimumSize = new Vector2(220, 0);
        side.AddChild(_empty);
        var scroll = UiKit.Inset(UiKit.Scroll(side));
        scroll.CustomMinimumSize = new Vector2(250, 0);
        AddChild(scroll);
        AddChild(BuildDetail());
    }

    public void Setup(PlayerHangar hangar) => _hangar = hangar;

    /// <summary>A blueprint in words: "LZ-1 Lazer özgün planı", "LZ-1 Lazer kopya planı (10 üretim)".</summary>
    public static string PlanName(OwnedBlueprint plan) =>
        plan.RunsLeft is { } runs ? IndustryBuildPanel.CopyText(plan.Product, runs) : $"{BlueprintCatalog.Name(plan.Product)} özgün planı";

    /// <summary>What research did for a blueprint, in words ("malzeme −%3, süre −%8"; empty: nothing yet).</summary>
    public static string Research(OwnedBlueprint blueprint)
    {
        var parts = new List<string>();
        if (blueprint.MaterialLevel > 0) parts.Add($"malzeme −%{blueprint.MaterialLevel * ResearchCatalog.MaterialPercent}");
        if (blueprint.TimeLevel > 0) parts.Add($"süre −%{blueprint.TimeLevel * ResearchCatalog.TimePercent}");
        return string.Join(", ", parts);
    }

    private Control BuildDetail()
    {
        var column = UiKit.Column(8);
        var head = UiKit.Row(8);
        _icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(36, 36),
        };
        head.AddChild(_icon);
        var names = UiKit.Column(0);
        names.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name = UiKit.Label("", 18, UiStyle.Heading);
        _kind = UiKit.Label("", 12, UiStyle.TextDim);
        names.AddChild(_name);
        names.AddChild(_kind);
        head.AddChild(names);
        column.AddChild(head);

        var original = UiKit.Column(8);
        _material = BuildStudy(original, JobKind.ResearchMaterial, $"Malzeme: her seviye %{ResearchCatalog.MaterialPercent} daha az parça");
        _time = BuildStudy(original, JobKind.ResearchTime, $"Süre: her seviye %{ResearchCatalog.TimePercent} daha kısa üretim");
        BuildCopying(original);
        _original = original;
        column.AddChild(original);

        var copy = UiKit.Column(8);
        _copyText = UiKit.Label("", 13, UiStyle.Text, wrap: true);
        _copyText.CustomMinimumSize = new Vector2(300, 0);
        copy.AddChild(_copyText);
        _discard = UiKit.Button("", OnDiscardPressed, 30);
        copy.AddChild(_discard);
        _copy = copy;
        column.AddChild(copy);

        column.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        _why = UiKit.Label("", 12, UiStyle.Amber, wrap: true);
        _why.CustomMinimumSize = new Vector2(300, 0);
        column.AddChild(_why);
        _detail = column;
        var panel = UiKit.Inset(column, 10);
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        panel.CustomMinimumSize = new Vector2(330, 0);
        return panel;
    }

    private StudyRow BuildStudy(Container into, JobKind kind, string title)
    {
        into.AddChild(UiKit.Label(title, 13, UiStyle.Heading));
        var (bar, level) = UiKit.TextBar(UiStyle.Accent, 16, 11);
        into.AddChild(bar);
        var row = UiKit.Row(8);
        row.AddChild(UiKit.Label("Seviye", 13, UiStyle.TextDim));
        var levels = new AmountPicker { Presets = Steps, Max = ResearchCatalog.MaxLevel };
        levels.AmountChanged += _ => _hangar?.NotifyChanged();
        row.AddChild(levels);
        var cost = Cost();
        row.AddChild(cost);
        var start = UiKit.Button("Araştır", () => _hangar.Send(HangarActionType.StartResearch, _selected, levels.Current(), (int)kind), 28);
        row.AddChild(start);
        into.AddChild(row);
        return new StudyRow(kind, bar, level, levels, cost, start);
    }

    private void BuildCopying(Container into)
    {
        into.AddChild(UiKit.Label("Kopyalama", 13, UiStyle.Heading));
        var row = UiKit.Row(8);
        _copies = new AmountPicker { Presets = Steps, Max = ResearchCatalog.MaxCopiesAtOnce, CustomMinimumSize = new Vector2(56, 0) };
        _copies.AmountChanged += _ => _hangar?.NotifyChanged();
        row.AddChild(_copies);
        row.AddChild(UiKit.Label("kopya, her biri", 13, UiStyle.TextDim));
        _runs = new AmountPicker { Presets = Steps, Max = ResearchCatalog.MaxCopyRuns, CustomMinimumSize = new Vector2(56, 0) };
        _runs.AmountChanged += _ => _hangar?.NotifyChanged();
        row.AddChild(_runs);
        row.AddChild(UiKit.Label("üretimlik", 13, UiStyle.TextDim));
        into.AddChild(row);
        var bottom = UiKit.Row(8);
        _copyCost = Cost();
        bottom.AddChild(_copyCost);
        _copyStart = UiKit.Button("Kopyala", () => _hangar.Send(HangarActionType.CopyBlueprint, _selected, _runs.Current(), _copies.Current()), 28);
        bottom.AddChild(_copyStart);
        into.AddChild(bottom);
    }

    private static Label Cost()
    {
        var label = UiKit.Label("", 12);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }

    private const string NotHere = "Bu plan burada değil: bulunduğu istasyonda kullanılır ya da geminin deposunda başka bir üsse taşınır.";

    private void OnDiscardPressed()
    {
        if (_askedDiscard) _hangar.Send(HangarActionType.DiscardBlueprint, _selected);
        _askedDiscard = !_askedDiscard;
        _hangar.NotifyChanged();
    }

    private void Select(int id)
    {
        _selected = id;
        _askedDiscard = false;
        _hangar.NotifyChanged();
    }

    public void Refresh(HangarState state, bool atBase)
    {
        var places = string.Join(',', Ordered(state).Select(plan => $"{plan.Id}@{plan.At}"));
        if (places != _shownPlaces) BuildList(state);
        _shownPlaces = places;
        _empty.Visible = state.Blueprints.Count == 0;
        var plan = state.Blueprints.Find(owned => owned.Id == _selected);
        if (plan is null && Ordered(state).FirstOrDefault() is { } first)
        {
            (_selected, _askedDiscard) = (first.Id, false);
            plan = first;
        }
        foreach (var owned in state.Blueprints)
        {
            var (button, note) = _entries[owned.Id];
            button.SetPressedNoSignal(owned.Id == _selected);
            note.Text = state.Jobs.Exists(job => job.Blueprint == owned.Id) ? "İşte"
                : owned.IsCopy ? $"Kopya: {owned.RunsLeft}"
                : $"{owned.MaterialLevel} / {owned.TimeLevel}";
            note.AddThemeColorOverride("font_color", owned.IsCopy ? UiStyle.Accent : UiStyle.Good);
        }
        _detail.Visible = plan is not null;
        if (plan is null) return;

        var (icon, tint) = IndustryBuildPanel.Look(plan.Product);
        _icon.Texture = UiStyle.Icon(icon);
        _icon.Modulate = tint;
        _name.Text = BlueprintCatalog.Name(plan.Product);
        _kind.Text = $"{(plan.IsCopy ? "Kopya plan" : "Özgün plan: sınırsız kullanılır")} · {UiKit.PlaceName(state, plan.At)}";
        var here = state.IsHere(plan.At);
        _original.Visible = !plan.IsCopy;
        _copy.Visible = plan.IsCopy;
        var busy = state.Jobs.Exists(job => job.Blueprint == plan.Id);
        if (plan.IsCopy)
        {
            var research = Research(plan);
            _copyText.Text = $"{plan.RunsLeft} üretim kaldı; bitince plan da biter. Üret sekmesinde bu planı seçip kullanırsın."
                             + (research.Length > 0 ? $"\nAraştırılmış: {research}." : "");
            _discard.Text = _askedDiscard ? "Emin misin?" : "Kopyayı Sil";
            _discard.Disabled = busy || !here;
            _why.Text = busy ? "Bu plan bir işte kullanılıyor." : here ? "" : NotHere;
            return;
        }
        var why = UiKit.LockText(state.Skills, BlueprintCatalog.Needs(plan.Product)) ?? (busy ? "Bu plan bir işte kullanılıyor."
            : !here ? NotHere
            : state.Jobs.Count(job => !job.IsBuild) >= IndustryRules.ResearchSlots ? "Aynı anda tek araştırma ya da kopyalama yapılır; süren iş bitip teslim alınınca yenisi başlar."
            : "");
        _why.Text = why;
        var free = atBase && why.Length == 0;
        RefreshStudy(state, plan, _material, free);
        RefreshStudy(state, plan, _time, free);
        _runs.Max = IndustryRules.MaxCopyRuns(plan.Product);
        var builds = ResearchCatalog.BuildsOfCopies(_runs.Value, _copies.Value);
        var room = IndustryRules.CopyRoom(state) >= _copies.Value;
        ShowCost(state, plan, _copyCost, builds);
        _copyStart.Disabled = !free || !room || state.Credits < IndustryRules.ResearchFee(plan.Product, builds);
        _copyStart.TooltipText = room ? "Kopya, özgün planın o anki araştırmasını taşır." : $"En fazla {ResearchCatalog.MaxCopies} kopya planın olabilir.";
    }

    private static void RefreshStudy(HangarState state, OwnedBlueprint plan, StudyRow row, bool free)
    {
        var level = plan.LevelOf(row.Kind);
        var left = ResearchCatalog.MaxLevel - level;
        UiKit.SetBar(row.Bar, level, ResearchCatalog.MaxLevel);
        row.Level.Text = $"{level} / {ResearchCatalog.MaxLevel}";
        row.Levels.Max = System.Math.Max(1, left);
        row.Levels.Disabled = left == 0;
        if (left == 0)
        {
            row.Cost.Text = "Tamamlandı";
            row.Cost.AddThemeColorOverride("font_color", UiStyle.Good);
            row.Start.Disabled = true;
            return;
        }
        var builds = ResearchCatalog.Builds(row.Kind, level, row.Levels.Value);
        ShowCost(state, plan, row.Cost, builds);
        row.Start.Disabled = !free || state.Credits < IndustryRules.ResearchFee(plan.Product, builds);
    }

    private static void ShowCost(HangarState state, OwnedBlueprint plan, Label label, double builds)
    {
        var fee = IndustryRules.ResearchFee(plan.Product, builds);
        label.Text = $"{IndustryBuildPanel.Time(IndustryRules.ResearchMs(state, plan.Product, builds))}, {UiKit.Money(fee, Currency.Credits)}";
        label.AddThemeColorOverride("font_color", state.Credits >= fee ? UiStyle.Text : UiStyle.Bad);
    }

    /// <summary>Originals first, then copies, each in the order of the build tab.</summary>
    private static IEnumerable<OwnedBlueprint> Ordered(HangarState state)
    {
        var order = BlueprintCatalog.All.Select((product, index) => (product, index)).ToDictionary(pair => pair.product, pair => pair.index);
        return state.Blueprints.OrderBy(plan => plan.IsCopy).ThenBy(plan => order[plan.Product]).ThenBy(plan => plan.Id);
    }

    private void BuildList(HangarState state)
    {
        UiKit.Clear(_list);
        _entries.Clear();
        bool? copies = null;
        foreach (var plan in Ordered(state))
        {
            if (copies != plan.IsCopy) _list.AddChild(UiKit.Label(plan.IsCopy ? "Kopya planlar" : "Özgün planlar", 13, UiStyle.Heading));
            copies = plan.IsCopy;
            var id = plan.Id;
            var (button, end) = IndustryBuildPanel.ProductButton(plan.Product, () => Select(id));
            var note = UiKit.Label("", 11);
            note.MouseFilter = MouseFilterEnum.Ignore;
            end.AddChild(note);
            button.TooltipText = UiKit.PlaceName(state, plan.At) + "\n" + (plan.IsCopy ? "Kopya plan: kalan üretim sayısı" : "Özgün plan: malzeme ve süre araştırmasının seviyesi");
            _list.AddChild(button);
            _entries[id] = (button, note);
        }
    }
}
