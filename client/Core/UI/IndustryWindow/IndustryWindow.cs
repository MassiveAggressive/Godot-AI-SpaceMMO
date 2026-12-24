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
/// Production (U), in six tabs: what can be built (<see cref="IndustryBuildPanel"/>), the blueprints, researched and copied
/// there (<see cref="IndustryPlansPanel"/>), the jobs running
/// (<see cref="IndustryJobsPanel"/>), the refinery (a row for each part: what the amount set takes, what the depot has of
/// it, "Rafine Et"), items taken apart (<see cref="IndustryDismantlePanel"/>) and the station depot (a row for each material held or stored, moved between the holds and the depot
/// by the amount set). It opens anywhere, to look; but for buying blueprints the buttons work only at a base station (the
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
    private GridContainer _depotRows = null!;
    private Label _depotEmpty = null!;
    private Label _hold = null!;
    private Button _storeAll = null!;
    private readonly Dictionary<MaterialType, DepotRow> _materials = new();
    private readonly Dictionary<PartType, PartRow> _parts = new();

    private sealed record DepotRow(Label Held, Label Stored, AmountPicker Amount, Button Store, Button Take);

    private sealed record PartRow(Label Owned, IReadOnlyList<Label> Cost, AmountPicker Amount, Button Refine);

    public override void _Ready()
    {
        base._Ready();
        CustomMinimumSize = new Vector2(Math.Max(CustomMinimumSize.X, 640), Math.Max(CustomMinimumSize.Y, 440));
        var column = UiKit.Column(8);
        column.SizeFlagsVertical = SizeFlags.ExpandFill;
        Frame.GetNode<Control>("Body").AddChild(column);

        _where = Note("Üretim, rafineri ve depo yalnızca üs istasyonunda çalışır; plan her yerde alınır.", UiStyle.Amber);
        column.AddChild(_where);
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(_tabs);
        AddTab("Üret", _build);
        AddTab("Planlar", _plans);
        AddTab("İşler", _jobs);
        AddTab("Rafineri", BuildRefinery());
        AddTab("Sökme", _dismantle);
        AddTab("Depo", BuildDepot());
        _message = UiKit.Label("", 13, UiStyle.Bad);
        _message.CustomMinimumSize = new Vector2(0, 18);
        column.AddChild(_message);
        if (OS.IsDebugBuild())
            column.AddChild(UiKit.Button($"Test: depoya her hammaddeden +{DevGrantUnits:N0}",
                () => _hangar.Send(HangarActionType.DevGrantMaterials, DevGrantUnits), 28));
    }

    private void AddTab(string title, Control content)
    {
        content.Name = title;
        _tabs.AddChild(content);
    }

    private Control BuildDepot()
    {
        var column = UiKit.Column(8);
        column.AddChild(Note("Depo sınırsızdır, iki üssünde de aynıdır ve gemin yok edilse de güvendedir.", UiStyle.TextDim));
        _depotRows = new GridContainer { Columns = 6 };
        _depotRows.AddThemeConstantOverride("h_separation", 10);
        _depotRows.AddThemeConstantOverride("v_separation", 4);
        var list = UiKit.Column(6);
        list.AddChild(_depotRows);
        _depotEmpty = Note("Gemide de depoda da hammadde yok. Maden kaz ya da yaratıkların bıraktığı kutuları topla.", UiStyle.TextDim);
        list.AddChild(_depotEmpty);
        column.AddChild(UiKit.Scroll(list));
        var bottom = UiKit.Row(10);
        _hold = UiKit.Label("", 13, UiStyle.TextDim);
        _hold.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bottom.AddChild(_hold);
        _storeAll = UiKit.Button("Hepsini Depoya Koy", () => _hangar.Send(HangarActionType.DepotStore, 0));
        _storeAll.TooltipText = "Geminin ve petin deposundaki bütün hammaddeleri istasyon deposuna koyar.";
        bottom.AddChild(_storeAll);
        column.AddChild(bottom);
        return column;
    }

    private Control BuildRefinery()
    {
        var column = UiKit.Column(8);
        _waste = Note("", UiStyle.TextDim);
        column.AddChild(_waste);
        var rows = new GridContainer { Columns = 5 };
        rows.AddThemeConstantOverride("h_separation", 10);
        rows.AddThemeConstantOverride("v_separation", 8);
        foreach (var title in new[] { "Parça", "Eldeki", "Gereken (depodaki)", "Adet", "" }) rows.AddChild(UiKit.Label(title, 12, UiStyle.TextDim));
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

    /// <summary>Opens the window on a tab (0 build, 1 blueprints, 2 jobs, 3 refinery, 4 taking apart, 5 depot).</summary>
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
        RefreshDepot(state, atBase);
        RefreshRefinery(state, atBase);
    }

    private void RefreshDepot(HangarState state, bool atBase)
    {
        var shown = MaterialCatalog.All.Where(type => state.AllMaterialCount(type) > 0 || state.DepotCount(type) > 0).ToList();
        if (!shown.SequenceEqual(_materials.Keys)) BuildDepotRows(shown);
        _depotRows.Visible = shown.Count > 0;
        _depotEmpty.Visible = shown.Count == 0;
        foreach (var (type, row) in _materials)
        {
            var held = state.AllMaterialCount(type);
            var stored = state.DepotCount(type);
            row.Held.Text = held.ToString("N0");
            row.Stored.Text = stored.ToString("N0");
            // The amount follows the larger of the two until the player picks another; each button takes what there is.
            var all = row.Amount.Value == row.Amount.Max;
            row.Amount.Max = Math.Max(1, Math.Max(held, stored));
            if (all) row.Amount.Value = row.Amount.Max;
            row.Store.Disabled = !atBase || held == 0;
            row.Take.Disabled = !atBase || stored == 0 || state.CargoRoom == 0;
            row.Take.TooltipText = state.CargoRoom == 0 ? "Geminin deposu dolu." : "Geminin deposuna sığdığı kadarını alır.";
        }
        _hold.Text = $"Geminin deposu: {state.MaterialsHeld:N0} / {state.CargoCapacity:N0}";
        _storeAll.Disabled = !atBase || !HangarRules.HeldMaterials(state).Any();
    }

    private void BuildDepotRows(IReadOnlyList<MaterialType> shown)
    {
        UiKit.Clear(_depotRows);
        _materials.Clear();
        if (shown.Count == 0) return;
        foreach (var title in new[] { "Hammadde", "Gemide", "Depoda", "Adet", "", "" })
        {
            var heading = UiKit.Label(title, 12, UiStyle.TextDim);
            if (title is "Gemide" or "Depoda") heading.HorizontalAlignment = HorizontalAlignment.Right;
            _depotRows.AddChild(heading);
        }
        foreach (var type in shown)
        {
            var material = type;
            var name = UiKit.Label(MaterialCatalog.Get(type).Name, 13, MaterialsWindow.ColorOf(type));
            name.CustomMinimumSize = new Vector2(96, 0);
            name.TooltipText = MaterialsWindow.Describe(type);
            name.MouseFilter = MouseFilterEnum.Pass;
            var held = Number(UiStyle.Text);
            held.TooltipText = "Geminin ve petin deposunda";
            held.MouseFilter = MouseFilterEnum.Pass;
            var stored = Number(UiStyle.Amber);
            var amount = new AmountPicker { Presets = AmountPicker.SellAmounts, UpToMax = true, CustomMinimumSize = new Vector2(90, 0), Max = 1 };
            var store = UiKit.Button("Depoya Koy", () => _hangar.Send(HangarActionType.DepotStore, (int)material, amount.Current()), 28);
            var take = UiKit.Button("Gemiye Al", () => _hangar.Send(HangarActionType.DepotTake, (int)material, amount.Current()), 28);
            foreach (var part in new Control[] { name, held, stored, amount, store, take }) _depotRows.AddChild(part);
            _materials[type] = new DepotRow(held, stored, amount, store, take);
        }
    }

    private void RefreshRefinery(HangarState state, bool atBase)
    {
        var yield = IndustryRules.YieldPercent(state);
        _waste.Text = $"İstasyon deposundaki hammaddeyi parçaya çevirir. Rafinerinin verimi %{yield}: gerisi boşa gider, yazan miktarlar bunu içerir.";
        foreach (var (type, row) in _parts)
        {
            var most = RefineCatalog.MaxParts(type, state.Depot, yield);
            row.Owned.Text = state.PartCount(type).ToString("N0");
            row.Amount.Max = Math.Max(1, most); // with too little for one, the row still shows what one takes
            row.Amount.Disabled = most == 0;
            row.Refine.Disabled = !atBase || most == 0;
            row.Refine.TooltipText = most == 0 ? "Depodaki hammadde bir parçaya yetmiyor." : $"Depodaki hammadde {most:N0} parçaya yeter.";
            foreach (var ((material, units), label) in RefineCatalog.Cost(type, row.Amount.Value, yield).Zip(row.Cost))
            {
                var have = state.DepotCount(material);
                label.Text = $"{units:N0} {MaterialCatalog.Get(material).Name} ({have:N0})";
                label.AddThemeColorOverride("font_color", have >= units ? UiStyle.Text : UiStyle.Bad);
            }
        }
    }
}
