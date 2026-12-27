using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The "Üret" tab of the production window: on the left everything that can be built (dim without its blueprint, a
/// padlock where the skills do not reach), on the right the chosen one: the parts it takes and what this station has of
/// them, the blueprint used (the original or a copy), the amount, the time and the fee, and the button that buys the
/// blueprint or, once there is one here, starts the job. Blueprints and parts of other stations do not count; it says where they are.
/// </summary>
[GlobalClass]
public partial class IndustryBuildPanel : HBoxContainer
{
    private static readonly int[] ItemRuns = [1, 5, 10, 50, 100];

    private static readonly (string Title, Func<Product, bool> Has)[] Sections =
    [
        ("Silahlar", product => product.Kind == ProductKind.Item && !ItemCatalog.Get((ItemType)product.Type).IsMiningTool),
        ("Maden araçları", product => product.Kind == ProductKind.Item && ItemCatalog.Get((ItemType)product.Type).IsMiningTool),
        ("Cephane", product => product.Kind == ProductKind.Ammo),
        ("Gemiler", product => product.Kind == ProductKind.Ship),
        ("Dronlar ve pet", product => product.Kind is ProductKind.Drone or ProductKind.Pet),
    ];

    private PlayerHangar _hangar = null!;
    private Product _selected = BlueprintCatalog.All[0];
    private readonly Dictionary<Product, Entry> _entries = new();

    private TextureRect _icon = null!;
    private Label _name = null!;
    private OptionButton _plan = null!;
    /// <summary>The blueprint chosen for the selected product (0: the original, bought or not).</summary>
    private int _planId;
    private readonly List<(int Id, string Text)> _shownPlans = new();
    private Label _lock = null!;
    private readonly List<(Label Name, Label Count)> _parts = new();
    private Label _runsTitle = null!;
    private AmountPicker _runs = null!;
    private Label _makes = null!;
    private Label _time = null!;
    private Label _fee = null!;
    private Label _shop = null!;
    private Label _why = null!;
    private Button _start = null!;

    private sealed record Entry(Button Button, Label State, TextureRect Lock);

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 10);
        var list = UiKit.Column(2);
        foreach (var (title, has) in Sections)
        {
            list.AddChild(UiKit.Label(title, 13, UiStyle.Heading));
            foreach (var product in BlueprintCatalog.All.Where(has)) list.AddChild(MakeEntry(product));
        }
        var scroll = UiKit.Inset(UiKit.Scroll(list));
        scroll.CustomMinimumSize = new Vector2(250, 0);
        AddChild(scroll);
        AddChild(BuildDetail());
    }

    public void Setup(PlayerHangar hangar) => _hangar = hangar;

    /// <summary>Icon and color of a product (the shop's).</summary>
    public static (string Icon, Color Tint) Look(Product product) => product.Kind switch
    {
        ProductKind.Item => (UiStyle.IconName(ItemCatalog.Get((ItemType)product.Type).Category), UiStyle.TierColor((ItemType)product.Type)),
        ProductKind.Ship => ("Ship", UiStyle.Heading),
        ProductKind.Drone => ("Drone", UiStyle.Accent),
        ProductKind.Ammo => (AmmoCatalog.IsRocket((AmmoType)product.Type) ? "Rocket" : "Ammo", UiStyle.Good),
        _ => ("Pet", new Color(0.45f, 1f, 0.85f)),
    };

    /// <summary>An amount of a product in words: "3 × LZ-1 Lazer".</summary>
    public static string Text(Product product, int count) => count == 1 ? BlueprintCatalog.Name(product) : $"{count:N0} × {BlueprintCatalog.Name(product)}";

    /// <summary>What a job makes, in words: "3 × LZ-1 Lazer", "LZ-1 Lazer planı: malzeme araştırması (seviye 5)", "2 × LZ-1 Lazer kopya planı (10 üretim)".</summary>
    public static string Text(IndustryJob job) => job.Kind switch
    {
        JobKind.Build => Text(job.Product, job.Count),
        JobKind.ResearchMaterial => $"{BlueprintCatalog.Name(job.Product)} planı: malzeme araştırması (seviye {job.Runs})",
        JobKind.ResearchTime => $"{BlueprintCatalog.Name(job.Product)} planı: süre araştırması (seviye {job.Runs})",
        _ => $"{job.Count} × {CopyText(job.Product, job.Runs)}",
    };

    /// <summary>A blueprint copy in words.</summary>
    public static string CopyText(Product product, int runs) => $"{BlueprintCatalog.Name(product)} kopya planı ({runs} üretim)";

    /// <summary>A time in its two largest units: "1 sa 20 dk", "2 dk 5 sn".</summary>
    public static string Time(long ms)
    {
        var seconds = (ms + 999) / 1000;
        if (seconds < 60) return $"{seconds} sn";
        if (seconds < 3600) return seconds % 60 == 0 ? $"{seconds / 60} dk" : $"{seconds / 60} dk {seconds % 60} sn";
        var (hours, minutes) = (seconds / 3600, seconds % 3600 / 60);
        if (hours >= 24) return hours % 24 == 0 ? $"{hours / 24} gün" : $"{hours / 24} gün {hours % 24} sa";
        return minutes == 0 ? $"{hours} sa" : $"{hours} sa {minutes} dk";
    }

    /// <summary>A product as an entry of a list, and the row at its right end for a note.</summary>
    public static (Button Button, HBoxContainer End) ProductButton(Product product, Action pressed)
    {
        var (icon, tint) = Look(product);
        var button = new Button
        {
            Text = BlueprintCatalog.Name(product),
            Icon = UiStyle.Icon(icon),
            ToggleMode = true,
            ThemeTypeVariation = UiStyle.RowButton,
            FocusMode = FocusModeEnum.None,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, 24),
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeConstantOverride("icon_max_width", 16);
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, tint);
        button.Pressed += pressed;
        var end = UiKit.Row(4);
        end.Alignment = AlignmentMode.End;
        end.MouseFilter = MouseFilterEnum.Ignore;
        end.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, 6);
        button.AddChild(end);
        return (button, end);
    }

    private Control MakeEntry(Product product)
    {
        var (button, end) = ProductButton(product, () =>
        {
            (_selected, _planId) = (product, 0);
            _shownPlans.Clear();
            _runs.Value = 1;
            _hangar.NotifyChanged();
        });
        var owned = UiKit.Label("Plan var", 11, UiStyle.Good);
        owned.MouseFilter = MouseFilterEnum.Ignore;
        var padlock = UiKit.Lock(13);
        end.AddChild(owned);
        end.AddChild(padlock);
        _entries[product] = new Entry(button, owned, padlock);
        return button;
    }

    private Control BuildDetail()
    {
        var column = UiKit.Column(6);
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
        names.AddChild(_name);
        head.AddChild(names);
        column.AddChild(head);
        _plan = new OptionButton { FocusMode = FocusModeEnum.None, ClipText = true, MouseDefaultCursorShape = CursorShape.PointingHand };
        _plan.AddThemeFontSizeOverride("font_size", 12);
        _plan.ItemSelected += index =>
        {
            _planId = _shownPlans[(int)index].Id;
            _hangar.NotifyChanged();
        };
        column.AddChild(_plan);
        _lock = UiKit.Label("", 12, UiStyle.Bad);
        column.AddChild(_lock);

        var parts = new GridContainer { Columns = 2 };
        parts.AddThemeConstantOverride("h_separation", 16);
        parts.AddThemeConstantOverride("v_separation", 3);
        parts.AddChild(UiKit.Label("Parça", 12, UiStyle.TextDim));
        parts.AddChild(UiKit.Label("Burada / gereken", 12, UiStyle.TextDim));
        for (var i = 0; i < RefineCatalog.All.Count; i++)
        {
            var row = (UiKit.Label("", 13), UiKit.Label("", 13));
            parts.AddChild(row.Item1);
            parts.AddChild(row.Item2);
            _parts.Add(row);
        }
        column.AddChild(parts);

        var amount = UiKit.Row(8);
        _runsTitle = UiKit.Label("Adet", 13, UiStyle.TextDim);
        amount.AddChild(_runsTitle);
        _runs = new AmountPicker { Presets = ItemRuns, Max = IndustryRules.MaxRuns(_selected) };
        _runs.AmountChanged += _ => _hangar?.NotifyChanged();
        amount.AddChild(_runs);
        _makes = UiKit.Label("", 13, UiStyle.Text);
        amount.AddChild(_makes);
        column.AddChild(amount);

        var values = UiKit.StatGrid();
        _time = UiKit.AddStat(values, "Süre");
        _fee = UiKit.AddStat(values, "İş ücreti");
        _shop = UiKit.AddStat(values, "Mağazada");
        column.AddChild(values);

        var room = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(room);
        _why = UiKit.Label("", 12, UiStyle.Amber);
        column.AddChild(_why);
        _start = UiKit.Button("", OnStartPressed, 30);
        column.AddChild(_start);
        var panel = UiKit.Inset(column, 10);
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        panel.CustomMinimumSize = new Vector2(330, 0);
        return panel;
    }

    private void OnStartPressed()
    {
        if (_hangar.State is not { } state) return;
        if (Chosen(state) is { } blueprint) _hangar.Send(HangarActionType.StartJob, blueprint.Id, _runs.Current());
        else _hangar.Send(HangarActionType.BuyBlueprint, _selected.ToId());
    }

    /// <summary>The blueprint to build with (null: the original, which is not bought).</summary>
    private OwnedBlueprint? Chosen(HangarState state) =>
        state.Blueprints.Find(owned => owned.Id == _planId && owned.IsCopy && owned.Product == _selected && state.IsHere(owned.At)) ?? state.BlueprintFor(_selected);

    /// <summary>The original and the copies of the product to choose from; without the original the first free copy is taken.</summary>
    private OwnedBlueprint? RefreshPlans(HangarState state)
    {
        var original = state.BlueprintFor(_selected);
        var copies = state.Blueprints.Where(owned => owned.IsCopy && owned.Product == _selected && state.IsHere(owned.At)).ToList();
        if (_planId != 0 && !copies.Exists(copy => copy.Id == _planId))
        {
            _planId = 0; // used up: choose again
            _shownPlans.Clear();
        }
        if (_planId == 0 && original is null && _shownPlans.Count == 0)
            _planId = (copies.Find(copy => !state.Jobs.Exists(job => job.Blueprint == copy.Id)) ?? copies.FirstOrDefault())?.Id ?? 0;
        var plans = new List<(int Id, string Text)>
        {
            (0, original is null ? Elsewhere(state, _selected) is { } far ? $"Özgün plan burada değil: {UiKit.PlaceName(state, far.At)}" : "Özgün plan: sende yok" : "Özgün plan" + Researched(original)),
        };
        plans.AddRange(copies.Select(copy => (copy.Id, $"Kopya plan: {copy.RunsLeft} üretim kaldı{Researched(copy)}")));
        if (!plans.SequenceEqual(_shownPlans))
        {
            _shownPlans.Clear();
            _shownPlans.AddRange(plans);
            _plan.Clear();
            foreach (var (_, text) in plans) _plan.AddItem(text);
        }
        _plan.Selected = Math.Max(0, plans.FindIndex(plan => plan.Id == _planId));
        return Chosen(state);
    }

    /// <summary>The original kept where it cannot be used from here.</summary>
    private static OwnedBlueprint? Elsewhere(HangarState state, Product product) =>
        state.Blueprints.Find(owned => owned.Product == product && !owned.IsCopy && !state.IsHere(owned.At));

    private static string Researched(OwnedBlueprint plan) => IndustryPlansPanel.Research(plan) is { Length: > 0 } text ? $" ({text})" : "";

    public void Refresh(HangarState state, bool atBase)
    {
        foreach (var (product, entry) in _entries)
        {
            var owned = state.Blueprints.Exists(plan => plan.Product == product);
            var here = state.Blueprints.Exists(plan => plan.Product == product && state.IsHere(plan.At));
            var open = Requirements.Meets(state.Skills, BlueprintCatalog.Needs(product));
            entry.Button.SetPressedNoSignal(product == _selected);
            entry.Button.Modulate = owned ? Colors.White : new Color(1, 1, 1, open ? 0.75f : 0.5f);
            entry.State.Visible = owned;
            entry.State.Text = !here ? "Başka yerde" : state.BlueprintFor(product) is null ? "Kopya var" : "Plan var";
            entry.State.AddThemeColorOverride("font_color", here ? UiStyle.Good : UiStyle.TextDim);
            entry.Lock.Visible = !open;
        }

        var (icon, tint) = Look(_selected);
        var blueprint = RefreshPlans(state);
        _runs.Max = Math.Max(1, blueprint is null ? IndustryRules.MaxRuns(_selected) : IndustryRules.MaxRuns(blueprint));
        var runs = _runs.Value;
        var materialLevel = blueprint?.MaterialLevel ?? 0;
        var locked = UiKit.LockText(state.Skills, BlueprintCatalog.Needs(_selected));
        var batch = BlueprintCatalog.Get(_selected).Batch;
        _icon.Texture = UiStyle.Icon(icon);
        _icon.Modulate = tint;
        _name.Text = BlueprintCatalog.Name(_selected);
        _lock.Text = locked ?? "";
        _lock.Visible = locked is not null;
        var cost = BlueprintCatalog.Cost(_selected, runs, materialLevel).ToList();
        for (var i = 0; i < _parts.Count; i++)
        {
            var (name, count) = _parts[i];
            name.Visible = count.Visible = i < cost.Count;
            if (i >= cost.Count) continue;
            var have = state.PartCount(cost[i].Part);
            name.Text = RefineCatalog.Get(cost[i].Part).Name;
            count.Text = $"{have:N0} / {cost[i].Count:N0}";
            count.AddThemeColorOverride("font_color", have >= cost[i].Count ? UiStyle.Good : UiStyle.Bad);
        }
        _runsTitle.Text = batch == 1 ? "Adet" : "Parti";
        _makes.Text = batch == 1 ? "" : $"= {runs * batch:N0} adet";
        var fee = IndustryRules.Fee(_selected, runs, materialLevel);
        _time.Text = Time(IndustryRules.DurationMs(state, _selected, runs, blueprint?.TimeLevel ?? 0));
        _fee.Text = UiKit.Money(fee, Currency.Credits);
        _shop.Text = UiKit.Money(BlueprintCatalog.ShopPrice(_selected) * runs, Currency.Credits);

        if (blueprint is null)
        {
            var price = BlueprintCatalog.Price(_selected);
            _start.Text = $"Planı Satın Al ({UiKit.Money(price, Currency.Credits)})";
            _why.Text = locked is not null ? "" : !atBase ? "Plan üs istasyonunda alınır ve orada kalır." : state.Credits < price ? "Kredin plana yetmiyor."
                : Elsewhere(state, _selected) is null ? "" : "Bu planın var ama başka yerde; oradan getirebilir ya da yenisini alabilirsin.";
            _start.Disabled = !atBase || locked is not null || state.Credits < price;
            return;
        }
        var why = locked is not null ? ""
            : state.Jobs.Exists(job => job.Blueprint == blueprint.Id) ? "Bu plan bir işte kullanılıyor."
            : state.Jobs.Count(job => job.IsBuild) >= IndustryRules.JobSlots(state) ? "Süren iş bitip teslim alınınca yenisi başlar."
            : IndustryRules.RunsInStock(state, blueprint) < runs ? atBase ? "Bu istasyondaki parçalar yetmiyor; Rafineri sekmesinde yapılır." : ""
            : state.Credits < fee ? "Kredin iş ücretine yetmiyor."
            : "";
        _start.Text = "Üretimi Başlat";
        _why.Text = why;
        _start.Disabled = !atBase || locked is not null || why.Length > 0;
    }
}
