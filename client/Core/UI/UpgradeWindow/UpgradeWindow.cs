using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Upgrades (U), anywhere: on the left the items (strongest first) or the drones, on the right the chosen one's level,
/// what the next level gives and what it costs (Eter items in Eter, everything else in credits).
/// </summary>
[GlobalClass]
public partial class UpgradeWindow : HudWindow
{
    private const float CellStep = ItemCell.CellSize + 4;

    private PlayerHangar _hangar = null!;
    private TabBar _tabs = null!;
    private GridContainer _grid = null!;
    private int? _selectedItem;
    private int? _selectedDrone;

    private Label _name = null!;
    private Label _level = null!;
    private Label _now = null!;
    private Label _next = null!;
    private Button _upgrade = null!;
    private Label _message = null!;

    public override void _Ready()
    {
        base._Ready();
        var main = UiKit.Row(10);
        Frame.GetNode<Control>("Body").AddChild(main);

        var left = UiKit.Column(6);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _tabs = new TabBar { FocusMode = FocusModeEnum.None, ClipTabs = false };
        _tabs.AddTab("Eşyalar");
        _tabs.AddTab("Dronlar");
        _tabs.TabChanged += _ => Refresh();
        left.AddChild(_tabs);
        _grid = new GridContainer { Columns = 6 };
        _grid.AddThemeConstantOverride("h_separation", 4);
        _grid.AddThemeConstantOverride("v_separation", 4);
        var list = UiKit.Inset(UiKit.Scroll(_grid));
        list.SizeFlagsVertical = SizeFlags.ExpandFill;
        left.AddChild(list);
        main.AddChild(left);

        var detail = UiKit.Column(6);
        _name = UiKit.Label("", 17, UiStyle.Heading, wrap: true);
        _level = UiKit.Label("", 14, UiStyle.Amber);
        _now = UiKit.Label("", 13, UiStyle.Text, wrap: true);
        _next = UiKit.Label("", 13, UiStyle.Good, wrap: true);
        _upgrade = UiKit.Button("Yükselt", OnUpgradePressed, 40);
        _message = UiKit.Label("", 13, UiStyle.Bad, wrap: true);
        detail.AddChild(_name);
        detail.AddChild(_level);
        detail.AddChild(_now);
        detail.AddChild(_next);
        detail.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        detail.AddChild(_message);
        detail.AddChild(_upgrade);
        var right = UiKit.Inset(detail, 10);
        right.CustomMinimumSize = new Vector2(240, 0);
        main.AddChild(right);
    }

    public void Setup(PlayerHangar hangar)
    {
        _hangar = hangar;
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

    /// <summary>Opens a tab: 0 items, 1 drones.</summary>
    public void OpenTab(int tab)
    {
        if (tab >= 0 && tab < _tabs.TabCount) _tabs.CurrentTab = tab;
        Open();
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        Refresh();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what != NotificationResized || _grid is null) return;
        var columns = Mathf.Clamp((int)((Size.X - 300) / CellStep), 3, 16);
        if (columns != _grid.Columns)
        {
            _grid.Columns = columns;
            Refresh();
        }
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    private bool ShowsDrones => _tabs.CurrentTab == 1;

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        UiKit.Clear(_grid);
        if (ShowsDrones) FillDrones(state);
        else FillItems(state);
        FillDetail(state);
    }

    private void FillItems(HangarState state)
    {
        var items = HangarWindow.Strongest(state.Items).ToList();
        if (_selectedItem is not { } id || state.FindItem(id) is null) _selectedItem = items.FirstOrDefault()?.Id;
        foreach (var item in items)
        {
            var cell = ItemCell.Create(CellZone.Inventory, item);
            cell.Selected = item.Id == _selectedItem;
            cell.Pressed += OnItemPressed;
            _grid.AddChild(cell);
        }
    }

    private void OnItemPressed(ItemCell cell)
    {
        if (cell.Item is null) return;
        _selectedItem = cell.Item.Id;
        _message.Text = "";
        foreach (var other in _grid.GetChildren().OfType<ItemCell>()) other.Selected = other == cell;
        if (_hangar.State is { } state) FillDetail(state);
    }

    private void FillDrones(HangarState state)
    {
        if (_selectedDrone is not { } id || state.FindDrone(id) is null) _selectedDrone = state.Drones.FirstOrDefault()?.Id;
        for (var n = 0; n < state.Drones.Count; n++)
        {
            var drone = state.Drones[n];
            var kind = DroneCatalog.Get(drone.Type);
            var button = new Button
            {
                Text = drone.Level > 0 ? $"{n + 1}  +{drone.Level}" : $"{n + 1}",
                TooltipText = $"{n + 1}. {kind.Name}",
                ClipText = true,
                Icon = UiStyle.Icon("Drone"),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Top,
                ToggleMode = true,
                ButtonPressed = drone.Id == _selectedDrone,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(ItemCell.CellSize, ItemCell.CellSize),
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            button.AddThemeConstantOverride("icon_max_width", 28);
            button.AddThemeColorOverride("icon_normal_color", drone.Type == DroneType.Sentinel ? UiStyle.Amber : UiStyle.Accent);
            button.AddThemeFontSizeOverride("font_size", 12);
            var id2 = drone.Id;
            button.Pressed += () =>
            {
                _selectedDrone = id2;
                _message.Text = "";
                Refresh();
            };
            _grid.AddChild(button);
        }
    }

    private void FillDetail(HangarState state)
    {
        var maxed = false;
        long cost = 0;
        var currency = Currency.Credits;
        var any = true;
        if (ShowsDrones)
        {
            if (_selectedDrone is { } id && state.FindDrone(id) is { } drone)
            {
                var kind = DroneCatalog.Get(drone.Type);
                _name.Text = $"{state.Drones.IndexOf(drone) + 1}. {kind.Name}";
                _level.Text = $"Seviye {drone.Level} / {HangarRules.MaxLevel}";
                _now.Text = $"Taşıdığı eşyalar +%{Bonus(drone.Level)}";
                maxed = drone.Level >= HangarRules.MaxLevel;
                _next.Text = maxed ? "" : $"Sonraki seviye: +%{Bonus(drone.Level + 1)}";
                cost = HangarRules.UpgradeCost(drone);
            }
            else any = false;
        }
        else if (_selectedItem is { } id && state.FindItem(id) is { } item)
        {
            var stats = ItemCatalog.Get(item.Type);
            _name.Text = item.Level > 0 ? $"{stats.Name} +{item.Level}" : stats.Name;
            _level.Text = $"Seviye {item.Level} / {HangarRules.MaxLevel}";
            _now.Text = HangarWindow.ItemEffect(stats, item.Level);
            maxed = item.Level >= HangarRules.MaxLevel;
            _next.Text = maxed ? "" : $"Sonraki seviye: {HangarWindow.ItemEffect(stats, item.Level + 1)}";
            cost = HangarRules.UpgradeCost(item);
            currency = stats.Currency;
        }
        else any = false;

        if (!any)
        {
            _name.Text = _level.Text = _now.Text = _next.Text = "";
            _upgrade.Visible = false;
            return;
        }
        _upgrade.Visible = true;
        _upgrade.Text = maxed ? "En yüksek seviye" : $"Yükselt ({UiKit.Money(cost, currency)})";
        var enough = state.Balance(currency) >= cost;
        _upgrade.Disabled = maxed || !enough;
        _upgrade.TooltipText = maxed || enough ? "" : currency == Currency.Eter ? "Eterin yetmiyor." : "Kredin yetmiyor.";
    }

    private static string Bonus(int level) => $"{(LoadoutMath.LevelFactor(level) - 1f) * 100:0}";

    private void OnUpgradePressed()
    {
        _message.Text = "";
        if (ShowsDrones && _selectedDrone is { } drone) _hangar.Send(HangarActionType.UpgradeDrone, drone);
        else if (!ShowsDrones && _selectedItem is { } item) _hangar.Send(HangarActionType.Upgrade, item);
    }
}
