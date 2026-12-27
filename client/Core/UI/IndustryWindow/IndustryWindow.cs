using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Production (U), in five tabs: what can be built (<see cref="IndustryBuildPanel"/>), the blueprints, researched and copied
/// there (<see cref="IndustryPlansPanel"/>), the jobs running
/// (<see cref="IndustryJobsPanel"/>), the refinery (a row for each part: what the amount set takes, what this station's
/// inventory has of it, "Rafine Et") and items taken apart (<see cref="IndustryDismantlePanel"/>). It opens anywhere, to look; the buttons work only at a base station (the
/// server checks it too).
/// </summary>
[GlobalClass]
public partial class IndustryWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;
    private const int DevGrantUnits = 10_000;
    private const float NumberWidth = 76f;

    private PlayerHangar _hangar = null!;
    private Func<bool> _atBase = () => false;
    private double _untilRefresh;
    private int _shownVersion;
    private bool _refused;

    private TabContainer _tabs = null!;
    private Label _message = null!;
    private readonly IndustryBuildPanel _build = new();
    private readonly IndustryPlansPanel _plans = new();
    private readonly IndustryJobsPanel _jobs = new();
    private readonly IndustryDismantlePanel _dismantle = new();
    private Label _waste = null!;
    private Label _where = null!;
    private readonly Dictionary<PartType, PartRow> _parts = new();

    private sealed record PartRow(Label Owned, IReadOnlyList<Label> Cost, AmountPicker Amount, Button Refine);

    public override void _Ready()
    {
        base._Ready();
        CustomMinimumSize = new Vector2(Math.Max(CustomMinimumSize.X, 640), Math.Max(CustomMinimumSize.Y, 440));
        var column = UiKit.Column(8);
        column.SizeFlagsVertical = SizeFlags.ExpandFill;
        Frame.GetNode<Control>("Body").AddChild(column);

        _where = Note("Üretim, rafineri, sökme ve plan alma yalnızca üs istasyonunda çalışır. Her üssün hammaddesi, parçaları ve işleri kendinindir.", UiStyle.Amber);
        column.AddChild(_where);
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(_tabs);
        AddTab("Üret", _build);
        AddTab("Planlar", _plans);
        AddTab("İşler", _jobs);
        AddTab("Rafineri", BuildRefinery());
        AddTab("Sökme", _dismantle);
        _message = UiKit.Label("", 13, UiStyle.Bad);
        _message.CustomMinimumSize = new Vector2(0, 18);
        column.AddChild(_message);
        if (OS.IsDebugBuild())
            column.AddChild(UiKit.Button($"Test: istasyona her hammaddeden +{DevGrantUnits:N0}",
                () => _hangar.Send(HangarActionType.DevGrantMaterials, DevGrantUnits), 28));
    }

    private void AddTab(string title, Control content)
    {
        content.Name = title;
        _tabs.AddChild(content);
    }

    private Control BuildRefinery()
    {
        var column = UiKit.Column(8);
        _waste = Note("", UiStyle.TextDim);
        column.AddChild(_waste);
        var rows = new GridContainer { Columns = 5 };
        rows.AddThemeConstantOverride("h_separation", 10);
        rows.AddThemeConstantOverride("v_separation", 8);
        foreach (var title in new[] { "Parça", "Burada", "Gereken (istasyondaki)", "Adet", "" }) rows.AddChild(UiKit.Label(title, 12, UiStyle.TextDim));
        foreach (var type in RefineCatalog.All)
        {
            var part = type;
            rows.AddChild(UiKit.Label(RefineCatalog.Get(type).Name, 13));
            var owned = Number(UiStyle.Amber);
            rows.AddChild(owned);
            var inputs = UiKit.Column(0);
            inputs.CustomMinimumSize = new Vector2(190, 0);
            inputs.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var cost = RefineCatalog.Get(type).Inputs.Select(_ => UiKit.Label("", 12)).ToList();
            foreach (var label in cost) inputs.AddChild(label);
            rows.AddChild(inputs);
            var amount = new AmountPicker { Presets = AmountPicker.SellAmounts, UpToMax = true, CustomMinimumSize = new Vector2(80, 0) };
            amount.AmountChanged += _ => Refresh();
            rows.AddChild(amount);
            var refine = UiKit.Button("Rafine Et", () => _hangar.Send(HangarActionType.Refine, (int)part, amount.Current()), 28);
            rows.AddChild(refine);
            _parts[type] = new PartRow(owned, cost, amount, refine);
        }
        column.AddChild(UiKit.Scroll(rows));
        return column;
    }

    /// <summary>A wrapped text with a width of its own: without one it is laid out one word a line first and the window keeps that height.</summary>
    private static Label Note(string text, Color color)
    {
        var label = UiKit.Label(text, 12, color, wrap: true);
        label.CustomMinimumSize = new Vector2(520, 0);
        return label;
    }

    private static Label Number(Color color)
    {
        var label = UiKit.Label("", 13, color);
        label.CustomMinimumSize = new Vector2(NumberWidth, 0);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        return label;
    }

    public void Setup(PlayerHangar hangar, Func<bool> atBase)
    {
        _hangar = hangar;
        _atBase = atBase;
        _build.Setup(hangar);
        _plans.Setup(hangar);
        _jobs.Setup(hangar);
        _dismantle.Setup(hangar);
        _hangar.Changed += OnChanged;
        _hangar.Refused += OnRefused;
    }

    private void OnRefused(string message)
    {
        _message.Text = message;
        _refused = true;
    }

    private void OnChanged()
    {
        // An answer of the server: the refusal it brought (told just before) stays, an older one goes.
        if (_hangar.Version != _shownVersion && !_refused) _message.Text = "";
        _shownVersion = _hangar.Version;
        _refused = false;
        Refresh();
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is null) return;
        _hangar.Changed -= OnChanged;
        _hangar.Refused -= OnRefused;
    }

    /// <summary>Opens the window on a tab (0 build, 1 blueprints, 2 jobs, 3 refinery, 4 taking apart).</summary>
    public void OpenTab(int tab)
    {
        if (tab >= 0 && tab < _tabs.GetTabCount()) _tabs.CurrentTab = tab;
        Open();
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds; // whether the ship is at a base changes without the hangar changing
        Refresh();
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        var atBase = _atBase();
        _where.Visible = !atBase;
        _build.Refresh(state, atBase);
        _plans.Refresh(state, atBase);
        _jobs.Refresh(state, atBase);
        _dismantle.Refresh(state, atBase);
        RefreshRefinery(state, atBase);
    }

    private void RefreshRefinery(HangarState state, bool atBase)
    {
        var yield = IndustryRules.YieldPercent(state);
        _waste.Text = $"Bu istasyonun envanterindeki hammaddeyi parçaya çevirir. Rafinerinin verimi %{yield}: gerisi boşa gider, yazan miktarlar bunu içerir.";
        foreach (var (type, row) in _parts)
        {
            var most = RefineCatalog.MaxParts(type, state.Depot, yield);
            row.Owned.Text = state.PartCount(type).ToString("N0");
            row.Amount.Max = Math.Max(1, most); // with too little for one, the row still shows what one takes
            row.Amount.Disabled = most == 0;
            row.Refine.Disabled = !atBase || most == 0;
            row.Refine.TooltipText = most == 0 ? "Bu istasyondaki hammadde bir parçaya yetmiyor." : $"Bu istasyondaki hammadde {most:N0} parçaya yeter.";
            foreach (var ((material, units), label) in RefineCatalog.Cost(type, row.Amount.Value, yield).Zip(row.Cost))
            {
                var have = state.DepotCount(material);
                label.Text = $"{units:N0} {MaterialCatalog.Get(material).Name} ({have:N0})";
                label.AddThemeColorOverride("font_color", have >= units ? UiStyle.Text : UiStyle.Bad);
            }
        }
    }
}
