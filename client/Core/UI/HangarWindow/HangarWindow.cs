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
/// The hangar (H): the player's ships and the active ship's equipment. Opens anywhere to look; changes are made only
/// at the station (the server checks again and the window shows its refusals).
/// <list type="bullet">
/// <item><b>Gemiler</b>: the ships the player owns as cards; the selected one's values with its own equipment, and
/// a button to fly it.</item>
/// <item><b>Donanım</b>: on the left one foldable section per slot kind of the active ship (lasers, generators),
/// each a grid of its slots; on the right the inventory, a grid of the items on no ship. Drag an item between
/// them, double press it, or select it and use the buttons below the inventory (also its upgrade).</item>
/// </list>
/// </summary>
[GlobalClass]
public partial class HangarWindow : HudWindow
{
    public const int ShipsTab = 0;
    public const int EquipmentTab = 1;

    private const int MinInventoryCells = 25;
    private const float CellStep = ItemCell.CellSize + 4;

    private PlayerHangar _hangar = null!;
    private Func<bool> _isDocked = () => false;
    private bool _shownDocked;

    private Label _stationNote = null!;
    private Label _credits = null!;
    private Label _message = null!;
    private TabContainer _tabs = null!;

    private GridContainer _shipGrid = null!;
    private ShipType? _selectedShip;
    private Label _shipName = null!;
    private GridContainer _shipStats = null!;
    private Button _useShip = null!;
    private Label _activeLabel = null!;

    /// <summary>Columns of the slot and inventory grids, fitted to the window's width (see <see cref="FitColumns"/>).</summary>
    private int _slotColumns = 6;
    private int _inventoryColumns = 5;
    private Control _inventoryColumn = null!;

    private Label _loadout = null!;
    private VBoxContainer _sections = null!;
    private readonly HashSet<CellZone> _folded = new();
    private Label _inventoryTitle = null!;
    private GridContainer _inventoryGrid = null!;
    private int? _selectedItem;
    private Label _itemName = null!;
    private Label _itemInfo = null!;
    private Button _fitButton = null!;
    private Button _upgradeButton = null!;

    public override void _Ready()
    {
        base._Ready();
        var body = Frame.GetNode<Control>("Body");
        var main = UiKit.Column(8);
        body.AddChild(main);

        var header = UiKit.Row();
        _stationNote = UiKit.Label("", 14);
        _stationNote.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _credits = UiKit.Label("", 17, UiStyle.Amber);
        header.AddChild(_stationNote);
        header.AddChild(_credits);
        main.AddChild(header);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _tabs.TabChanged += _ => Refresh();
        main.AddChild(_tabs);
        BuildShipsTab();
        BuildEquipmentTab();

        _message = UiKit.Label("", 14, UiStyle.Bad);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.CustomMinimumSize = new Vector2(0, 20);
        main.AddChild(_message);
    }

    /// <summary>Connects the window to the player's hangar and to the HUD's "at the station" check.</summary>
    public void Setup(PlayerHangar hangar, Func<bool> isDocked)
    {
        _hangar = hangar;
        _isDocked = isDocked;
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
        if (Visible && _isDocked() != _shownDocked) Refresh();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationResized && _inventoryGrid is not null) FitColumns();
    }

    /// <summary>
    /// Fits the grids to the window's width: the inventory gets about two fifths, the slot sections the rest. Grids
    /// with fixed columns would keep the window from getting narrower and leave space unused when it is wider.
    /// </summary>
    private void FitColumns()
    {
        var usable = Size.X - 60;
        var inventory = Mathf.Clamp((int)(usable * 0.4f / CellStep), 3, 14);
        var slots = Mathf.Clamp((int)((usable - inventory * CellStep - 40) / CellStep), 2, 20);
        _inventoryColumn.CustomMinimumSize = new Vector2(inventory * CellStep + 26, 0);
        _shipGrid.Columns = Mathf.Clamp((int)((usable - 320) / 140), 1, 8);
        if (inventory == _inventoryColumns && slots == _slotColumns) return;
        _inventoryColumns = inventory;
        _slotColumns = slots;
        _inventoryGrid.Columns = inventory;
        foreach (var section in _sections.GetChildren())
        foreach (var grid in section.GetChildren())
            if (grid is GridContainer g) g.Columns = slots;
        Refresh(); // the inventory fills whole rows
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    // ---- Ships ----

    private void BuildShipsTab()
    {
        var tab = UiKit.Row(10);
        tab.Name = "Gemiler";
        _tabs.AddChild(tab);

        _shipGrid = new GridContainer { Columns = 3 };
        _shipGrid.AddThemeConstantOverride("h_separation", 8);
        _shipGrid.AddThemeConstantOverride("v_separation", 8);
        var left = UiKit.Inset(UiKit.Scroll(_shipGrid));
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tab.AddChild(left);

        var details = UiKit.Column(8);
        _shipName = UiKit.Label("", 20, UiStyle.Heading);
        _shipStats = UiKit.StatGrid();
        _activeLabel = UiKit.Label("ETKİN", 26, UiStyle.Amber);
        _activeLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _useShip = UiKit.Button("Bu Gemiyi Kullan", OnUseShipPressed, 40);
        var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        details.AddChild(_shipName);
        details.AddChild(_shipStats);
        details.AddChild(spacer);
        details.AddChild(_activeLabel);
        details.AddChild(_useShip);
        var right = UiKit.Inset(details, 12);
        right.CustomMinimumSize = new Vector2(300, 0);
        tab.AddChild(right);
    }

    private void FillShips(HangarState state)
    {
        UiKit.Clear(_shipGrid);
        if (_selectedShip is not { } selected || !state.Owns(selected)) _selectedShip = selected = state.ActiveShip;
        foreach (var type in ShipCatalog.PlayerShips.Where(state.Owns))
        {
            var ship = ShipCatalog.Get(type);
            var active = state.ActiveShip == type;
            var card = new Button
            {
                Text = active ? $"{ship.Name}\n✔ Etkin" : ship.Name,
                Icon = UiStyle.Icon("Ship"),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Top,
                ToggleMode = true,
                ButtonPressed = type == selected,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(132, 122),
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            card.AddThemeConstantOverride("icon_max_width", 60);
            card.AddThemeColorOverride("icon_normal_color", ShipTint(type));
            card.AddThemeColorOverride("icon_hover_color", ShipTint(type).Lightened(0.2f));
            card.AddThemeColorOverride("icon_pressed_color", ShipTint(type).Lightened(0.2f));
            card.AddThemeColorOverride("icon_hover_pressed_color", ShipTint(type).Lightened(0.2f));
            if (active) card.AddThemeColorOverride("font_color", UiStyle.Amber);
            card.Pressed += () =>
            {
                _selectedShip = type;
                Refresh();
            };
            _shipGrid.AddChild(card);
        }

        var shown = ShipCatalog.Get(selected);
        var equipped = state.ItemsOn(selected).ToList();
        var stats = LoadoutMath.Compute(selected, equipped);
        var lasers = equipped.Count(i => ItemCatalog.Get(i.Type).UsesLaserSlot);
        _shipName.Text = shown.Name;
        UiKit.Clear(_shipStats);
        UiKit.AddStat(_shipStats, "Gövde", stats.MaxHull.ToString("N0"));
        UiKit.AddStat(_shipStats, "Kalkan", stats.MaxShield.ToString("N0"));
        UiKit.AddStat(_shipStats, "Hız", $"{stats.Speed:F1} m/s");
        UiKit.AddStat(_shipStats, "Lazer hasarı", $"{stats.LaserDamageMin}-{stats.LaserDamageMax}");
        UiKit.AddStat(_shipStats, "Menzil", $"{stats.LaserRange:F0} m");
        UiKit.AddStat(_shipStats, "Lazer slotu", $"{lasers} / {shown.LaserSlots}");
        UiKit.AddStat(_shipStats, "Jeneratör slotu", $"{equipped.Count - lasers} / {shown.GeneratorSlots}");

        var isActive = state.ActiveShip == selected;
        _activeLabel.Visible = isActive;
        _useShip.Visible = !isActive;
        _useShip.Disabled = !_shownDocked;
        _useShip.TooltipText = _shownDocked ? "" : "Gemi yalnızca üs istasyonunda değiştirilir.";
    }

    private void OnUseShipPressed()
    {
        if (_selectedShip is not { } ship) return;
        _message.Text = "";
        _hangar.Send(HangarActionType.ActivateShip, (int)ship);
    }

    private static Color ShipTint(ShipType type) => type switch
    {
        ShipType.Lancer => new Color(0.55f, 1f, 0.65f),
        ShipType.Bastion => new Color(1f, 0.78f, 0.4f),
        _ => new Color(0.6f, 0.85f, 1f),
    };

    // ---- Equipment ----

    private void BuildEquipmentTab()
    {
        var tab = UiKit.Row(10);
        tab.Name = "Donanım";
        _tabs.AddChild(tab);

        var left = UiKit.Column(6);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        left.AddChild(UiKit.Label("Ekipman", 16, UiStyle.Heading));
        _loadout = UiKit.Label("", 13, UiStyle.TextDim, wrap: true);
        left.AddChild(_loadout);
        _sections = UiKit.Column(6);
        left.AddChild(UiKit.Scroll(_sections));
        tab.AddChild(left);

        var right = UiKit.Column(6);
        _inventoryColumn = right;
        right.CustomMinimumSize = new Vector2(_inventoryColumns * CellStep + 26, 0);
        _inventoryTitle = UiKit.Label("Envanter", 16, UiStyle.Heading);
        right.AddChild(_inventoryTitle);
        _inventoryGrid = new GridContainer { Columns = _inventoryColumns };
        _inventoryGrid.AddThemeConstantOverride("h_separation", 4);
        _inventoryGrid.AddThemeConstantOverride("v_separation", 4);
        var inventory = UiKit.Inset(UiKit.Scroll(_inventoryGrid), 6);
        inventory.SizeFlagsVertical = SizeFlags.ExpandFill;
        right.AddChild(inventory);

        var detail = UiKit.Column(4);
        _itemName = UiKit.Label("", 15, UiStyle.Amber);
        _itemInfo = UiKit.Label("", 13, UiStyle.Text, wrap: true);
        var buttons = UiKit.Row(6);
        _fitButton = UiKit.Button("Tak", OnFitPressed);
        _fitButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _upgradeButton = UiKit.Button("Yükselt", OnUpgradePressed);
        _upgradeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        buttons.AddChild(_fitButton);
        buttons.AddChild(_upgradeButton);
        detail.AddChild(_itemName);
        detail.AddChild(_itemInfo);
        detail.AddChild(buttons);
        var detailPanel = UiKit.Inset(detail);
        detailPanel.CustomMinimumSize = new Vector2(0, 118);
        right.AddChild(detailPanel);
        tab.AddChild(right);
    }

    private void FillEquipment(HangarState state)
    {
        var ship = ShipCatalog.Get(state.ActiveShip);
        var stats = LoadoutMath.Compute(state);
        _loadout.Text = $"{ship.Name}: hasar {stats.LaserDamageMin}-{stats.LaserDamageMax}, kalkan {stats.MaxShield:N0}, " +
                        $"hız {stats.Speed:F1} m/s. Eşyayı sürükleyip bırak, çift tıkla ya da seçip alttaki düğmeleri kullan.";
        if (_selectedItem is { } id && state.FindItem(id) is null) _selectedItem = null;

        UiKit.Clear(_sections);
        var onShip = state.ItemsOn(state.ActiveShip).OrderBy(i => i.Type).ThenByDescending(i => i.Level).ToList();
        AddSection("Silahlar: Lazerler", CellZone.Lasers, ship.LaserSlots,
            onShip.Where(i => ItemCatalog.Get(i.Type).UsesLaserSlot).ToList());
        AddSection("Jeneratörler: Kalkan ve Motor", CellZone.Generators, ship.GeneratorSlots,
            onShip.Where(i => !ItemCatalog.Get(i.Type).UsesLaserSlot).ToList());

        UiKit.Clear(_inventoryGrid);
        var free = state.Items.Where(i => i.EquippedOn is null).OrderBy(i => i.Type).ThenByDescending(i => i.Level).ToList();
        _inventoryTitle.Text = $"Envanter ({free.Count})   ·   toplam eşya {state.Items.Count}/{HangarRules.MaxItems}";
        var columns = _inventoryColumns;
        var cells = Math.Max(MinInventoryCells, free.Count);
        cells = (cells + columns - 1) / columns * columns;
        for (var i = 0; i < cells; i++)
            _inventoryGrid.AddChild(MakeCell(CellZone.Inventory, i < free.Count ? free[i] : null));

        FillItemDetail(state);
    }

    private void AddSection(string title, CellZone zone, int slots, List<OwnedItem> items)
    {
        var section = new FoldableContainer { Title = $"{title}   ({items.Count}/{slots})", Folded = _folded.Contains(zone) };
        section.FoldingChanged += folded =>
        {
            if (folded) _folded.Add(zone);
            else _folded.Remove(zone);
        };
        var grid = new GridContainer { Columns = _slotColumns };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        for (var i = 0; i < Math.Max(slots, items.Count); i++)
            grid.AddChild(MakeCell(zone, i < items.Count ? items[i] : null));
        section.AddChild(grid);
        _sections.AddChild(section);
    }

    private ItemCell MakeCell(CellZone zone, OwnedItem? item)
    {
        var cell = ItemCell.Create(zone, item);
        cell.DragEnabled = _shownDocked;
        cell.Selected = item is not null && item.Id == _selectedItem;
        cell.Pressed += OnCellPressed;
        cell.DoublePressed += OnCellDoublePressed;
        cell.CanAccept = CanDrop;
        cell.Accepted = OnDropped;
        return cell;
    }

    private void OnCellPressed(ItemCell cell)
    {
        _selectedItem = cell.Item?.Id;
        foreach (var other in AllCells()) other.Selected = other.Item is not null && other.Item.Id == _selectedItem;
        if (_hangar.State is { } state) FillItemDetail(state);
    }

    private void OnCellDoublePressed(ItemCell cell)
    {
        if (cell.Item is not { } item) return;
        _selectedItem = item.Id;
        FitOrRemove(item);
    }

    private bool CanDrop(ItemCell target, int itemId)
    {
        if (!_shownDocked || _hangar.State is not { } state || state.FindItem(itemId) is not { } item) return false;
        if (target.Zone == CellZone.Inventory) return item.EquippedOn == state.ActiveShip;
        var stats = ItemCatalog.Get(item.Type);
        return item.EquippedOn != state.ActiveShip && ZoneOf(stats) == target.Zone && HasFreeSlot(state, stats);
    }

    private void OnDropped(ItemCell target, int itemId)
    {
        _selectedItem = itemId;
        _message.Text = "";
        _hangar.Send(target.Zone == CellZone.Inventory ? HangarActionType.Unequip : HangarActionType.Equip, itemId);
    }

    private void FillItemDetail(HangarState state)
    {
        if (_selectedItem is not { } id || state.FindItem(id) is not { } item)
        {
            _itemName.Text = "Bir eşya seç";
            _itemInfo.Text = "Eşyanın değerleri ve yükseltme bedeli burada görünür.";
            _fitButton.Visible = false;
            _upgradeButton.Visible = false;
            return;
        }

        var stats = ItemCatalog.Get(item.Type);
        var onActive = item.EquippedOn == state.ActiveShip;
        _itemName.Text = item.Level > 0 ? $"{stats.Name} +{item.Level}" : stats.Name;
        var where = item.EquippedOn is { } on ? $"{ShipCatalog.Get(on).Name} gemisinde takılı" : "Envanterde";
        _itemInfo.Text = $"{ItemEffect(stats, item.Level)}\n{where} · seviye {item.Level}/{HangarRules.MaxLevel}";

        _fitButton.Visible = true;
        _fitButton.Text = onActive ? "Çıkar" : "Tak";
        _fitButton.Disabled = !_shownDocked || (!onActive && !HasFreeSlot(state, stats));
        _fitButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda." : !onActive && !HasFreeSlot(state, stats) ? "Boş slot yok." : "";

        _upgradeButton.Visible = true;
        if (item.Level >= HangarRules.MaxLevel)
        {
            _upgradeButton.Text = "En yüksek seviye";
            _upgradeButton.Disabled = true;
        }
        else
        {
            var cost = HangarRules.UpgradeCost(item);
            _upgradeButton.Text = $"Yükselt ({cost:N0})";
            _upgradeButton.Disabled = !_shownDocked || state.Credits < cost;
        }
    }

    private void OnFitPressed()
    {
        if (_hangar.State?.FindItem(_selectedItem ?? -1) is { } item) FitOrRemove(item);
    }

    private void OnUpgradePressed()
    {
        if (_selectedItem is not { } id) return;
        _message.Text = "";
        _hangar.Send(HangarActionType.Upgrade, id);
    }

    private void FitOrRemove(OwnedItem item)
    {
        if (_hangar.State is not { } state) return;
        if (!_shownDocked)
        {
            _message.Text = "Donanım yalnızca üs istasyonunda değiştirilir.";
            return;
        }
        _message.Text = "";
        if (item.EquippedOn == state.ActiveShip)
            _hangar.Send(HangarActionType.Unequip, item.Id);
        else if (HasFreeSlot(state, ItemCatalog.Get(item.Type)))
            _hangar.Send(HangarActionType.Equip, item.Id);
        else
            _message.Text = "Bu eşya için boş slot yok; önce gemiden bir eşya çıkar.";
    }

    private IEnumerable<ItemCell> AllCells() =>
        _inventoryGrid.GetChildren().OfType<ItemCell>()
            .Concat(_sections.GetChildren().SelectMany(s => s.GetChildren()).SelectMany(g => g.GetChildren()).OfType<ItemCell>());

    private static CellZone ZoneOf(ItemStats item) => item.UsesLaserSlot ? CellZone.Lasers : CellZone.Generators;

    private static bool HasFreeSlot(HangarState state, ItemStats item) =>
        HangarRules.UsedSlots(state, state.ActiveShip, item) < HangarRules.SlotsFor(state.ActiveShip, item);

    /// <summary>What an item adds, at <paramref name="level"/>.</summary>
    public static string ItemEffect(ItemStats item, int level)
    {
        var factor = LoadoutMath.LevelFactor(level);
        return item.Category switch
        {
            ItemCategory.Laser => $"{Math.Round(item.DamageMin * factor)}-{Math.Round(item.DamageMax * factor)} hasar",
            ItemCategory.Shield => $"+{Math.Round(item.Shield * factor):N0} kalkan",
            ItemCategory.Engine => $"+{item.Speed * factor:F1} m/s hız",
            _ => "",
        };
    }

    // ---- Both ----

    private void Refresh()
    {
        if (!Visible) return;
        _shownDocked = _isDocked();
        if (_hangar?.State is not { } state)
        {
            _stationNote.Text = "Hangar bilgisi bekleniyor...";
            return;
        }
        _credits.Text = $"Kredi: {state.Credits:N0}";
        _stationNote.Text = _shownDocked
            ? "Üs istasyonundasın: gemi ve donanım değiştirilebilir."
            : "Yalnızca bakabilirsin: değişiklik için üs istasyonuna dön.";
        _stationNote.AddThemeColorOverride("font_color", _shownDocked ? UiStyle.Good : UiStyle.Amber);
        if (_tabs.CurrentTab == ShipsTab) FillShips(state);
        else FillEquipment(state);
    }
}
