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
/// Upgrades (U), anywhere: on the left the items in foldable sections by kind (lasers, rocket launchers, shields...;
/// strongest first, like the hangar's inventory) or the drones by kind, on the right the chosen one's level, what the
/// next level gives and what it costs (Eter items in Eter, everything else in credits). Folded sections stay folded.
/// The Pet tab raises the pet's level (<see cref="PetCatalog"/>): more hull, and slots open now and then. The Ships
/// tab raises the ships owned (<see cref="HangarRules.UpgradeShip"/>): more hull and a little speed. Engineering
/// skills make every cost here lower.
/// </summary>
[GlobalClass]
public partial class UpgradeWindow : HudWindow
{
    private const float CellStep = ItemCell.CellSize + 4;

    private PlayerHangar _hangar = null!;
    private TabBar _tabs = null!;
    private VBoxContainer _sections = null!;
    private int _columns = 6;
    private readonly HashSet<ItemCategory> _foldedItems = new();
    private readonly HashSet<DroneType> _foldedDrones = new();
    private int? _selectedItem;
    private int? _selectedDrone;
    private ShipType? _selectedShip;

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
        _tabs.AddTab("Pet");
        _tabs.AddTab("Gemiler");
        _tabs.TabChanged += _ => Refresh();
        left.AddChild(_tabs);
        _sections = UiKit.Column(6);
        _sections.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var list = UiKit.Inset(UiKit.Scroll(_sections));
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

    /// <summary>Opens a tab: 0 items, 1 drones, 2 the pet, 3 ships.</summary>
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
        if (what != NotificationResized || _sections is null) return;
        var columns = Mathf.Clamp((int)((Size.X - 320) / CellStep), 3, 16);
        if (columns != _columns)
        {
            _columns = columns;
            Refresh();
        }
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    private bool ShowsDrones => _tabs.CurrentTab == 1;
    private bool ShowsPet => _tabs.CurrentTab == 2;
    private bool ShowsShips => _tabs.CurrentTab == 3;

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        UiKit.Clear(_sections);
        if (ShowsShips) FillShips(state);
        else if (ShowsPet) FillPet(state);
        else if (ShowsDrones) FillDrones(state);
        else FillItems(state);
        FillDetail(state);
    }

    private void FillItems(HangarState state)
    {
        var items = HangarWindow.Strongest(state.Items).ToList();
        if (_selectedItem is not { } id || state.FindItem(id) is null) _selectedItem = items.FirstOrDefault()?.Id;
        foreach (var category in HangarWindow.InventoryCategories)
        {
            var ofKind = items.Where(i => ItemCatalog.Get(i.Type).Category == category).ToList();
            if (ofKind.Count == 0) continue;
            var grid = Section($"{HangarWindow.CategoryName(category)}   ({ofKind.Count})", _foldedItems, category);
            foreach (var item in ofKind)
            {
                var cell = ItemCell.Create(CellZone.Inventory, item);
                cell.Selected = item.Id == _selectedItem;
                cell.Pressed += OnItemPressed;
                grid.AddChild(cell);
            }
        }
        if (items.Count == 0) _sections.AddChild(UiKit.Label("Yükseltilecek eşya yok.", 13, UiStyle.TextDim));
    }

    private void OnItemPressed(ItemCell cell)
    {
        if (cell.Item is null) return;
        _selectedItem = cell.Item.Id;
        _message.Text = "";
        foreach (var other in Cells<ItemCell>()) other.Selected = other == cell;
        if (_hangar.State is { } state) FillDetail(state);
    }

    private void FillDrones(HangarState state)
    {
        if (_selectedDrone is not { } id || state.FindDrone(id) is null) _selectedDrone = state.Drones.FirstOrDefault()?.Id;
        foreach (var kind in state.Drones.Select(d => d.Type).Distinct().Order())
        {
            var ofKind = state.Drones.Where(d => d.Type == kind).OrderByDescending(d => d.Level).ToList();
            var grid = Section($"{DroneCatalog.Get(kind).Name}   ({ofKind.Count})", _foldedDrones, kind);
            foreach (var drone in ofKind)
            {
                var cell = DroneCell.Create(drone);
                cell.Selected = drone.Id == _selectedDrone;
                cell.Pressed += OnDronePressed;
                grid.AddChild(cell);
            }
        }
        if (state.Drones.Count == 0) _sections.AddChild(UiKit.Label("Dronun yok.", 13, UiStyle.TextDim));
    }

    private void OnDronePressed(DroneCell cell)
    {
        _selectedDrone = cell.Drone.Id;
        _message.Text = "";
        foreach (var other in Cells<DroneCell>()) other.Selected = other == cell;
        if (_hangar.State is { } state) FillDetail(state);
    }

    private void FillPet(HangarState state)
    {
        if (state.Pet is not { } pet)
        {
            _sections.AddChild(UiKit.Label("Petin yok. Mağazanın Pet bölümünden alabilirsin.", 13, UiStyle.TextDim, wrap: true));
            return;
        }
        var grid = UiKit.StatGrid();
        for (var level = 0; level <= PetCatalog.MaxLevel; level++)
        {
            var mark = level == pet.Level ? "  ◀" : "";
            UiKit.AddStat(grid, $"Seviye {level}{mark}",
                $"{PetCatalog.MaxHull(level):N0} gövde · {PetCatalog.MaxShield(level):N0} kalkan · {PetCatalog.LaserSlots(level)} lazer slotu · {PetCatalog.ModuleSlots(level)} modül");
        }
        _sections.AddChild(grid);
    }

    private void FillShips(HangarState state)
    {
        var owned = ShipCatalog.PlayerShips.Where(state.Owns).ToList();
        if (_selectedShip is not { } chosen || !state.Owns(chosen)) _selectedShip = state.ActiveShip;
        foreach (var ship in owned)
        {
            var level = state.ShipLevel(ship);
            var name = ShipCatalog.Get(ship).Name + (level > 0 ? $" +{level}" : "");
            var button = UiKit.Button($"{name}   (seviye {level} / {HangarRules.MaxLevel})", () =>
            {
                _selectedShip = ship;
                _message.Text = "";
                Refresh();
            }, 34);
            button.ToggleMode = true;
            button.ButtonPressed = ship == _selectedShip;
            button.Alignment = HorizontalAlignment.Left;
            _sections.AddChild(button);
        }
    }

    /// <summary>A ship's hull, shield and speed at upgrade <paramref name="level"/>.</summary>
    private static string ShipLevel(ShipType ship, int level)
    {
        var stats = ShipCatalog.Get(ship);
        return $"Gövde {MathF.Round(stats.MaxHull * (1f + HangarRules.ShipHullBonus * level)):N0}, " +
               $"kalkan {MathF.Round(stats.MaxShield * (1f + HangarRules.ShipHullBonus * level)):N0}, " +
               $"hız {stats.Speed * (1f + HangarRules.ShipSpeedBonus * level):0.#}";
    }

    /// <summary>What the pet has at <paramref name="level"/>.</summary>
    private static string PetLevel(int level) =>
        $"Gövde {PetCatalog.MaxHull(level):N0}\nKalkan {PetCatalog.MaxShield(level):N0}\nLazer slotu {PetCatalog.LaserSlots(level)}, modül slotu {PetCatalog.ModuleSlots(level)}";

    /// <summary>A foldable section (remembered folded in <paramref name="folded"/>) with a grid for its cells.</summary>
    private GridContainer Section<T>(string title, HashSet<T> folded, T key)
    {
        var section = new FoldableContainer { Title = title, Folded = folded.Contains(key) };
        section.FoldingChanged += isFolded =>
        {
            if (isFolded) folded.Add(key);
            else folded.Remove(key);
        };
        var grid = new GridContainer { Columns = _columns };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        section.AddChild(grid);
        _sections.AddChild(section);
        return grid;
    }

    private IEnumerable<T> Cells<T>() where T : Node =>
        _sections.GetChildren().SelectMany(section => section.GetChildren()).OfType<GridContainer>()
            .SelectMany(grid => grid.GetChildren().OfType<T>());

    private void FillDetail(HangarState state)
    {
        var maxed = false;
        long cost = 0;
        var currency = Currency.Credits;
        var any = true;
        if (ShowsShips)
        {
            if (_selectedShip is { } ship && state.Owns(ship))
            {
                var level = state.ShipLevel(ship);
                _name.Text = ShipCatalog.Get(ship).Name;
                _level.Text = $"Seviye {level} / {HangarRules.MaxLevel}";
                _now.Text = ShipLevel(ship, level);
                maxed = level >= HangarRules.MaxLevel;
                _next.Text = maxed ? "" : $"Sonraki seviye: {ShipLevel(ship, level + 1)}";
                cost = maxed ? 0 : HangarRules.ShipUpgradeCost(ship, level, state);
            }
            else any = false;
        }
        else if (ShowsPet)
        {
            if (state.Pet is { } pet)
            {
                _name.Text = PetCatalog.Name;
                _level.Text = $"Seviye {pet.Level} / {PetCatalog.MaxLevel}";
                _now.Text = PetLevel(pet.Level);
                maxed = pet.Level >= PetCatalog.MaxLevel;
                _next.Text = maxed ? "" : $"Sonraki seviye:\n{PetLevel(pet.Level + 1)}";
                cost = maxed ? 0 : HangarRules.PetUpgradeCost(pet.Level, state);
            }
            else any = false;
        }
        else if (ShowsDrones)
        {
            if (_selectedDrone is { } id && state.FindDrone(id) is { } drone)
            {
                var kind = DroneCatalog.Get(drone.Type);
                _name.Text = kind.Name;
                _level.Text = $"Seviye {drone.Level} / {HangarRules.MaxLevel}";
                _now.Text = $"Taşıdığı eşyalar +%{Bonus(drone.Level)}";
                maxed = drone.Level >= HangarRules.MaxLevel;
                _next.Text = maxed ? "" : $"Sonraki seviye: +%{Bonus(drone.Level + 1)}";
                cost = HangarRules.UpgradeCost(drone, state);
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
            cost = HangarRules.UpgradeCost(item, state);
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
        if (ShowsShips && _selectedShip is { } ship) _hangar.Send(HangarActionType.UpgradeShip, (int)ship);
        else if (ShowsPet) _hangar.Send(HangarActionType.UpgradePet, 0);
        else if (ShowsDrones && _selectedDrone is { } drone) _hangar.Send(HangarActionType.UpgradeDrone, drone);
        else if (!ShowsDrones && !ShowsShips && !ShowsPet && _selectedItem is { } item) _hangar.Send(HangarActionType.Upgrade, item);
    }
}
