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
/// padlock where the skills do not reach), on the right the chosen one: the parts it takes and what the depot has of
/// them, the amount, the time and the fee, and the button that buys the blueprint or, once owned, starts the job.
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
    private Label _plan = null!;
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

    private Control MakeEntry(Product product)
    {
        var (icon, tint) = Look(product);
        var button = new Button
        {
            Text = BlueprintCatalog.Name(product),
            Icon = UiStyle.Icon(icon),
            ToggleMode = true,
            FocusMode = FocusModeEnum.None,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, 26),
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeConstantOverride("icon_max_width", 16);
        foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, tint);
        button.Pressed += () =>
        {
            _selected = product;
            _runs.Max = IndustryRules.MaxRuns(product);
            _runs.Value = 1;
            _hangar.NotifyChanged();
        };
        var end = UiKit.Row(4);
        end.Alignment = AlignmentMode.End;
        end.MouseFilter = MouseFilterEnum.Ignore;
        end.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, 6);
        var owned = UiKit.Label("Plan var", 11, UiStyle.Good);
        owned.MouseFilter = MouseFilterEnum.Ignore;
        var padlock = UiKit.Lock(13);
        end.AddChild(owned);
        end.AddChild(padlock);
        button.AddChild(end);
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
        _plan = UiKit.Label("", 12, UiStyle.TextDim);
        names.AddChild(_name);
        names.AddChild(_plan);
        head.AddChild(names);
        column.AddChild(head);
        _lock = UiKit.Label("", 12, UiStyle.Bad);
        column.AddChild(_lock);

        var parts = new GridContainer { Columns = 2 };
        parts.AddThemeConstantOverride("h_separation", 16);
        parts.AddThemeConstantOverride("v_separation", 3);
        parts.AddChild(UiKit.Label("Parça", 12, UiStyle.TextDim));
        parts.AddChild(UiKit.Label("Eldeki / gereken", 12, UiStyle.TextDim));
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
        _start = UiKit.Button("", OnStartPressed, 36);
        column.AddChild(_start);
        var panel = UiKit.Inset(column, 10);
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        panel.CustomMinimumSize = new Vector2(330, 0);
        return panel;
    }

    private void OnStartPressed()
    {
        if (_hangar.State is not { } state) return;
        if (state.BlueprintFor(_selected) is { } blueprint) _hangar.Send(HangarActionType.StartJob, blueprint.Id, _runs.Current());
        else _hangar.Send(HangarActionType.BuyBlueprint, _selected.ToId());
    }

    public void Refresh(HangarState state, bool atBase)
    {
        foreach (var (product, entry) in _entries)
        {
            var owned = state.BlueprintFor(product) is not null;
            var open = Requirements.Meets(state.Skills, BlueprintCatalog.Needs(product));
            entry.Button.SetPressedNoSignal(product == _selected);
            entry.Button.Modulate = owned ? Colors.White : new Color(1, 1, 1, open ? 0.75f : 0.5f);
            entry.State.Visible = owned;
            entry.Lock.Visible = !open;
        }

        var (icon, tint) = Look(_selected);
        var runs = _runs.Value;
        var blueprint = state.BlueprintFor(_selected);
        var locked = UiKit.LockText(state.Skills, BlueprintCatalog.Needs(_selected));
        var batch = BlueprintCatalog.Get(_selected).Batch;
        _icon.Texture = UiStyle.Icon(icon);
        _icon.Modulate = tint;
        _name.Text = BlueprintCatalog.Name(_selected);
        _plan.Text = blueprint is null ? "Planı sende yok" : "Özgün plan: sınırsız kullanılır";
        _lock.Text = locked ?? "";
        _lock.Visible = locked is not null;
        var cost = BlueprintCatalog.Cost(_selected, runs).ToList();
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
        var fee = IndustryRules.Fee(_selected, runs);
        _time.Text = Time(IndustryRules.DurationMs(state, _selected, runs));
        _fee.Text = UiKit.Money(fee, Currency.Credits);
        _shop.Text = UiKit.Money(BlueprintCatalog.ShopPrice(_selected) * runs, Currency.Credits);

        if (blueprint is null)
        {
            var price = BlueprintCatalog.Price(_selected);
            _start.Text = $"Planı Satın Al ({UiKit.Money(price, Currency.Credits)})";
            _why.Text = locked is null && state.Credits < price ? "Kredin plana yetmiyor." : "";
            _start.Disabled = locked is not null || state.Credits < price;
            return;
        }
        var why = locked is not null ? ""
            : state.Jobs.Count >= IndustryRules.JobSlots(state) ? "Süren iş bitip teslim alınınca yenisi başlar."
            : _selected.Kind == ProductKind.Pet && state.Pet is not null ? "Petin zaten var."
            : IndustryRules.RunsInStock(state, _selected) < runs ? "Parçalar yetmiyor; Rafineri sekmesinde yapılır."
            : state.Credits < fee ? "Kredin iş ücretine yetmiyor."
            : "";
        _start.Text = "Üretimi Başlat";
        _why.Text = why;
        _start.Disabled = !atBase || locked is not null || why.Length > 0;
    }
}
