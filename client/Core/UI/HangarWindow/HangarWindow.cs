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
/// <item><b>Donanım</b>: the configuration buttons (1, 2) choose which configuration of the active ship is shown and
/// changed (C or the ship window switches the one in use). On the left the equipment in two tabs: "Gemi", one
/// foldable section per slot kind of the active ship (lasers, generators), and "Dronlar", one foldable section per
/// drone with its slots (lasers and shield generators) and a button to sell it. Above them "Tümünü Çıkar" empties the
/// shown configuration (ship and drones), "Kaydet" keeps where every item is and "Geri Yükle" puts them back. On the right
/// the inventory, a foldable section per item kind with the items the active ship does not use in the shown
/// configuration (those used in the other one marked), strongest first. Items are a shared pool: an item fitted to
/// another ship can be fitted to this one too. Drag an item between them, double press it, or select it and use the
/// buttons below the inventory (also its upgrade).</item>
/// </list>
/// </summary>
[GlobalClass]
public partial class HangarWindow : HudWindow
{
    public const int ShipsTab = 0;
    public const int EquipmentTab = 1;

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
    /// <summary>The configuration shown and changed in the equipment tab (not necessarily the one in use).</summary>
    private int _editConfig;
    private readonly Button[] _configButtons = new Button[HangarState.ConfigCount];
    private Label _configNote = null!;
    private VBoxContainer _inventorySections = null!;
    private readonly HashSet<ItemCategory> _foldedInventory = new();
    private static readonly ItemCategory[] InventoryCategories =
        [ItemCategory.Laser, ItemCategory.RocketLauncher, ItemCategory.MultiLauncher, ItemCategory.Shield, ItemCategory.Engine];
    private VBoxContainer _sections = null!;
    private readonly HashSet<CellZone> _folded = new();
    private readonly HashSet<int> _foldedDrones = new();
    private TabBar _equipmentTabs = null!;
    private const int ShipEquipmentTab = 0;
    private Label _inventoryTitle = null!;
    private int? _selectedItem;
    private Label _itemName = null!;
    private Label _itemInfo = null!;
    private Button _fitButton = null!;
    private Button _upgradeButton = null!;
    private Button _clearButton = null!;
    private Button _saveButton = null!;
    private Button _restoreButton = null!;
    private ConfirmationDialog? _confirm;
    private Action? _confirmed;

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

    /// <summary>Opens a tab: 0 ships, 1 equipment, 2 equipment with the drones shown.</summary>
    public void OpenTab(int tab)
    {
        if (tab == 2)
        {
            _equipmentTabs.CurrentTab = 1;
            tab = EquipmentTab;
        }
        if (tab >= 0 && tab < _tabs.GetTabCount()) _tabs.CurrentTab = tab;
        Open();
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        _editConfig = 0; // show the configuration in use first
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (Visible && _isDocked() != _shownDocked) Refresh();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationResized && _inventorySections is not null) FitColumns();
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
        Refresh(); // the grids are built with the new columns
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
        // The active ship flies with the drones; another one would get them when chosen.
        var equipped = state.ItemsIn(selected, state.ActiveConfig).ToList();
        var droneItems = state.Items.Where(i => i.DroneIn(state.ActiveConfig) is { } d && state.FindDrone(d) is not null);
        var stats = LoadoutMath.Compute(selected, equipped.Concat(droneItems));
        int Fitted(SlotKind kind) => equipped.Count(i => ItemCatalog.Get(i.Type).Slot == kind);
        _shipName.Text = shown.Name;
        UiKit.Clear(_shipStats);
        UiKit.AddStat(_shipStats, "Gövde", stats.MaxHull.ToString("N0"));
        UiKit.AddStat(_shipStats, "Kalkan", stats.MaxShield.ToString("N0"));
        UiKit.AddStat(_shipStats, "Hız", $"{stats.Speed:F1} m/s");
        UiKit.AddStat(_shipStats, "Lazer hasarı", $"{stats.LaserDamageMin}-{stats.LaserDamageMax}");
        UiKit.AddStat(_shipStats, "Menzil", $"{stats.LaserRange:F0} m");
        UiKit.AddStat(_shipStats, "Lazer slotu", $"{Fitted(SlotKind.Laser)} / {shown.LaserSlots}");
        UiKit.AddStat(_shipStats, "Roketatar slotu", $"{Fitted(SlotKind.RocketLauncher)} / {shown.RocketLauncherSlots}");
        UiKit.AddStat(_shipStats, "Çoklu roketatar slotu", $"{Fitted(SlotKind.MultiLauncher)} / {shown.MultiLauncherSlots}");
        UiKit.AddStat(_shipStats, "Jeneratör slotu", $"{Fitted(SlotKind.Generator)} / {shown.GeneratorSlots}");
        UiKit.AddStat(_shipStats, "Dron", $"{state.Drones.Count} / {HangarRules.MaxDrones}");
        UiKit.AddStat(_shipStats, "Konfigürasyon", state.ActiveConfig.ToString());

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
        var top = UiKit.Row(4);
        var title = UiKit.Label("Ekipman", 16, UiStyle.Heading);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        _configNote = UiKit.Label("", 13, UiStyle.TextDim);
        top.AddChild(_configNote);
        for (var i = 0; i < HangarState.ConfigCount; i++)
        {
            var config = i + 1;
            var button = UiKit.Button(config.ToString(), () => ShowConfig(config), 30);
            button.ToggleMode = true;
            button.CustomMinimumSize = new Vector2(38, 30);
            button.TooltipText = $"Konfigürasyon {config}";
            top.AddChild(button);
            _configButtons[i] = button;
        }
        left.AddChild(top);
        _loadout = UiKit.Label("", 13, UiStyle.TextDim, wrap: true);
        left.AddChild(_loadout);
        var actions = UiKit.Row(6);
        _clearButton = UiKit.Button("Tümünü Çıkar", OnUnequipAllPressed);
        _saveButton = UiKit.Button("Kaydet", OnSaveLayoutPressed);
        _saveButton.TooltipText = "İki konfigürasyonda da her eşyanın nerede takılı olduğunu (bütün gemiler ve dronlar) kaydeder.";
        _restoreButton = UiKit.Button("Geri Yükle", OnRestoreLayoutPressed);
        actions.AddChild(_clearButton);
        actions.AddChild(_saveButton);
        actions.AddChild(_restoreButton);
        left.AddChild(actions);
        _equipmentTabs = new TabBar { FocusMode = FocusModeEnum.None, ClipTabs = false };
        _equipmentTabs.AddTab("Gemi");
        _equipmentTabs.AddTab("Dronlar");
        _equipmentTabs.TabChanged += _ => Refresh();
        left.AddChild(_equipmentTabs);
        _sections = UiKit.Column(6);
        left.AddChild(UiKit.Scroll(_sections));
        tab.AddChild(left);

        var right = UiKit.Column(6);
        _inventoryColumn = right;
        right.CustomMinimumSize = new Vector2(_inventoryColumns * CellStep + 26, 0);
        _inventoryTitle = UiKit.Label("Envanter", 16, UiStyle.Heading);
        right.AddChild(_inventoryTitle);
        _inventorySections = UiKit.Column(6);
        var inventory = UiKit.Scroll(_inventorySections);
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
        if (!HangarState.IsValidConfig(_editConfig)) _editConfig = state.ActiveConfig;
        for (var i = 0; i < _configButtons.Length; i++) _configButtons[i].SetPressedNoSignal(i + 1 == _editConfig);
        _configNote.Text = $"Kullanımda: {state.ActiveConfig}   ";

        var ship = ShipCatalog.Get(state.ActiveShip);
        var onShip = Strongest(state.ItemsIn(state.ActiveShip, _editConfig)).ToList();
        var stats = LoadoutMath.Compute(state.ActiveShip, state.ItemsInUse(_editConfig));
        _loadout.Text = $"{ship.Name}, konfigürasyon {_editConfig} (dronlarla): hasar {stats.LaserDamageMin}-{stats.LaserDamageMax}, " +
                        $"kalkan {stats.MaxShield:N0}, hız {stats.Speed:F1} m/s. Eşyayı sürükleyip bırak, çift tıkla ya da " +
                        "seçip alttaki düğmeleri kullan.";
        if (_selectedItem is { } id && state.FindItem(id) is null) _selectedItem = null;

        var anyFitted = state.Items.Any(i => i.IsUsedBy(state.ActiveShip, _editConfig));
        _clearButton.Disabled = !_shownDocked || !anyFitted;
        _clearButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : $"Konfigürasyon {_editConfig}'deki her şeyi çıkarır: {ship.Name} ve dronlar (öbür gemiler kalır).";
        _restoreButton.Disabled = !_shownDocked || state.SavedLayout is null;
        _restoreButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : state.SavedLayout is null ? "Henüz kayıt yok; önce Kaydet'e bas."
            : "Eşyaları kaydedilen yerlerine geri takar (iki konfigürasyon, bütün gemiler ve dronlar).";

        UiKit.Clear(_sections);
        _equipmentTabs.SetTabTitle(0, $"Gemi: {ship.Name}");
        _equipmentTabs.SetTabTitle(1, $"Dronlar ({state.Drones.Count}/{HangarRules.MaxDrones})");
        if (_equipmentTabs.CurrentTab == ShipEquipmentTab)
        {
            List<OwnedItem> In(SlotKind kind) => onShip.Where(i => ItemCatalog.Get(i.Type).Slot == kind).ToList();
            AddSection("Silahlar: Lazerler", CellZone.Lasers, ship.LaserSlots, In(SlotKind.Laser));
            AddSection("Silahlar: Roketatar", CellZone.RocketLauncher, ship.RocketLauncherSlots, In(SlotKind.RocketLauncher));
            AddSection("Silahlar: Çoklu Roketatar", CellZone.MultiLauncher, ship.MultiLauncherSlots, In(SlotKind.MultiLauncher));
            AddSection("Jeneratörler: Kalkan ve Hız", CellZone.Generators, ship.GeneratorSlots, In(SlotKind.Generator));
        }
        else
            AddDroneSections(state);

        // Items the active ship does not use in this configuration (on it or on a drone), by kind, strongest first;
        // those used in the other configuration are marked. Items on other ships are here too: the pool is shared.
        UiKit.Clear(_inventorySections);
        var free = state.Items.Where(i => !i.IsUsedBy(state.ActiveShip, _editConfig)).ToList();
        _inventoryTitle.Text = $"Envanter ({free.Count})   ·   toplam eşya {state.Items.Count}/{HangarRules.MaxItems}";
        foreach (var category in InventoryCategories)
            AddInventorySection(category, Strongest(free.Where(i => ItemCatalog.Get(i.Type).Category == category)).ToList());

        FillItemDetail(state);
    }

    /// <summary>A foldable section per drone with its slots (lasers and shield generators).</summary>
    private void AddDroneSections(HangarState state)
    {
        if (state.Drones.Count == 0)
        {
            _sections.AddChild(UiKit.Label("Dronun yok. Mağazanın Dronlar sekmesinden alabilirsin; dronlara lazer ve " +
                                           "kalkan jeneratörü takılır.", 13, UiStyle.TextDim, wrap: true));
            return;
        }
        for (var n = 0; n < state.Drones.Count; n++)
        {
            var drone = state.Drones[n];
            var index = n;
            var kind = DroneCatalog.Get(drone.Type);
            var items = Strongest(state.ItemsOnDrone(drone.Id, _editConfig)).ToList();
            var id = drone.Id;
            var section = Foldable($"{n + 1}. {kind.Name}   ({items.Count}/{kind.Slots})", _foldedDrones.Contains(id),
                folded => Remember(_foldedDrones, id, folded));
            var grid = new GridContainer { Columns = _slotColumns };
            grid.AddThemeConstantOverride("h_separation", 4);
            grid.AddThemeConstantOverride("v_separation", 4);
            for (var i = 0; i < Math.Max(kind.Slots, items.Count); i++)
            {
                var cell = MakeCell(CellZone.Drone, i < items.Count ? items[i] : null);
                cell.DroneId = drone.Id;
                if (cell.Item is null) cell.TooltipText = $"{kind.Name}: boş slot (lazer veya kalkan jeneratörü)";
                grid.AddChild(cell);
            }
            var content = UiKit.Column(4);
            content.AddChild(grid);
            var price = HangarRules.SellPrice(drone.Type);
            var sell = UiKit.Button($"Sat ({price:N0} kredi)", () => AskToSell(drone, index, price));
            sell.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            sell.TooltipText = "Fiyatının yarısına satar; taktığın eşyalar envantere döner.";
            content.AddChild(sell);
            section.AddChild(content);
            _sections.AddChild(section);
        }
    }

    private void AskToSell(OwnedDrone drone, int index, long price)
    {
        var id = drone.Id;
        Confirm($"{index + 1}. {DroneCatalog.Get(drone.Type).Name} dronunu {price:N0} krediye satmak istiyor musun?\n" +
                "Üstündeki eşyalar envantere döner.", () =>
        {
            _message.Text = "";
            _hangar.Send(HangarActionType.SellDrone, id);
        });
    }

    private void Confirm(string text, Action confirmed)
    {
        if (_confirm is null)
        {
            _confirm = new ConfirmationDialog { Title = "Emin misin?", OkButtonText = "Evet", CancelButtonText = "Vazgeç" };
            _confirm.Confirmed += OnConfirmed;
            AddChild(_confirm);
        }
        _confirmed = confirmed;
        _confirm.DialogText = text;
        _confirm.PopupCentered();
    }

    private void OnConfirmed()
    {
        var action = _confirmed;
        _confirmed = null;
        action?.Invoke();
    }

    private void AddInventorySection(ItemCategory category, List<OwnedItem> items)
    {
        var section = Foldable($"{CategoryName(category)}   ({items.Count})", _foldedInventory.Contains(category),
            folded => Remember(_foldedInventory, category, folded));
        var grid = new GridContainer { Columns = _inventoryColumns };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        var cells = Math.Max(_inventoryColumns, (items.Count + _inventoryColumns - 1) / _inventoryColumns * _inventoryColumns);
        for (var i = 0; i < cells; i++)
        {
            var item = i < items.Count ? items[i] : null;
            var cell = MakeCell(CellZone.Inventory, item);
            if (item is not null && item.IsUsedIn(3 - _editConfig))
            {
                cell.Note = $"K{3 - _editConfig}";
                cell.TooltipText += $" (konfigürasyon {3 - _editConfig}'de takılı)";
            }
            grid.AddChild(cell);
        }
        section.AddChild(grid);
        _inventorySections.AddChild(section);
    }

    private static FoldableContainer Foldable(string title, bool folded, Action<bool> changed)
    {
        var section = new FoldableContainer { Title = title, Folded = folded };
        section.FoldingChanged += isFolded => changed(isFolded);
        return section;
    }

    private static void Remember<T>(HashSet<T> folded, T key, bool isFolded)
    {
        if (isFolded) folded.Add(key);
        else folded.Remove(key);
    }

    /// <summary>Strongest first: by what the item adds at its level (damage, shield, speed), then by level.</summary>
    private static IEnumerable<OwnedItem> Strongest(IEnumerable<OwnedItem> items) =>
        items.OrderBy(i => ItemCatalog.Get(i.Type).Category).ThenByDescending(Power).ThenByDescending(i => i.Level);

    private static float Power(OwnedItem item)
    {
        var stats = ItemCatalog.Get(item.Type);
        var factor = LoadoutMath.LevelFactor(item.Level);
        var rocketsPerMinute = stats.ReloadMs > 0 ? Math.Max(stats.Salvo, 1) * 60_000f / stats.ReloadMs : 0f;
        return (stats.DamageMin + stats.DamageMax + stats.Shield + stats.Speed + rocketsPerMinute) * factor;
    }

    /// <summary>Shows configuration <paramref name="config"/> (to change it; the one in use stays).</summary>
    private void ShowConfig(int config)
    {
        _editConfig = config;
        _message.Text = "";
        Refresh();
    }

    private static string CategoryName(ItemCategory category) => category switch
    {
        ItemCategory.Laser => "Lazerler",
        ItemCategory.Shield => "Kalkanlar",
        ItemCategory.Engine => "Hız Jeneratörleri",
        ItemCategory.RocketLauncher => "Roketatarlar",
        ItemCategory.MultiLauncher => "Çoklu Roketatarlar",
        _ => category.ToString(),
    };

    private void AddSection(string title, CellZone zone, int slots, List<OwnedItem> items)
    {
        var section = Foldable($"{title}   ({items.Count}/{slots})", _folded.Contains(zone),
            folded => Remember(_folded, zone, folded));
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
        var stats = ItemCatalog.Get(item.Type);
        return target.Zone switch
        {
            CellZone.Inventory => item.IsUsedBy(state.ActiveShip, _editConfig),
            CellZone.Drone => !item.IsOnDrone(target.DroneId, _editConfig) && DroneCatalog.Carries(stats.Category)
                              && DroneHasFreeSlot(state, target.DroneId),
            _ => !item.IsIn(state.ActiveShip, _editConfig) && ZoneOf(stats) == target.Zone && HasFreeSlot(state, stats),
        };
    }

    private void OnDropped(ItemCell target, int itemId)
    {
        _selectedItem = itemId;
        _message.Text = "";
        switch (target.Zone)
        {
            case CellZone.Inventory:
                _hangar.Send(HangarActionType.Unequip, itemId, _editConfig);
                break;
            case CellZone.Drone:
                _hangar.Send(HangarActionType.EquipDrone, itemId, _editConfig, target.DroneId);
                break;
            default:
                _hangar.Send(HangarActionType.Equip, itemId, _editConfig);
                break;
        }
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
        var onActive = item.IsUsedBy(state.ActiveShip, _editConfig);
        _itemName.Text = item.Level > 0 ? $"{stats.Name} +{item.Level}" : stats.Name;
        var where = item.IsStored ? "Envanterde" : $"K1: {PlaceName(state, item, 1)} · K2: {PlaceName(state, item, 2)}";
        _itemInfo.Text = $"{ItemEffect(stats, item.Level)}\n{where} · seviye {item.Level}/{HangarRules.MaxLevel}";

        _fitButton.Visible = true;
        _fitButton.Text = onActive ? "Çıkar" : "Tak";
        var canFit = onActive || HasFreeSlot(state, stats) || FreeDroneFor(state, stats) is not null;
        _fitButton.Disabled = !_shownDocked || !canFit;
        _fitButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda." : !canFit ? "Boş slot yok." : "";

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

    private void OnUnequipAllPressed()
    {
        _message.Text = "";
        _hangar.Send(HangarActionType.UnequipAll, 0, _editConfig);
    }

    private void OnSaveLayoutPressed()
    {
        _message.Text = "";
        _hangar.Send(HangarActionType.SaveLayout, 0);
    }

    private void OnRestoreLayoutPressed()
    {
        _message.Text = "";
        _hangar.Send(HangarActionType.RestoreLayout, 0);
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
        var stats = ItemCatalog.Get(item.Type);
        if (item.IsUsedBy(state.ActiveShip, _editConfig))
            _hangar.Send(HangarActionType.Unequip, item.Id, _editConfig);
        else if (HasFreeSlot(state, stats))
            _hangar.Send(HangarActionType.Equip, item.Id, _editConfig);
        else if (FreeDroneFor(state, stats) is { } drone)
            _hangar.Send(HangarActionType.EquipDrone, item.Id, _editConfig, drone.Id);
        else
            _message.Text = "Bu eşya için boş slot yok; önce gemiden bir eşya çıkar.";
    }

    private IEnumerable<ItemCell> AllCells() => Cells(_inventorySections).Concat(Cells(_sections));

    private static IEnumerable<ItemCell> Cells(Node node) =>
        node.GetChildren().SelectMany(child => child is ItemCell cell ? [cell] : Cells(child));

    /// <summary>Where the item is in a configuration: the ships' names, the drone's, or "-".</summary>
    private static string PlaceName(HangarState state, OwnedItem item, int config)
    {
        var ships = item.ShipsIn(config);
        if (ships.Count > 0) return string.Join(", ", ships.Select(ship => ShipCatalog.Get(ship).Name));
        if (item.DroneIn(config) is { } id && state.FindDrone(id) is { } drone)
            return $"{state.Drones.IndexOf(drone) + 1}. {DroneCatalog.Get(drone.Type).Name}";
        return "-";
    }

    private bool DroneHasFreeSlot(HangarState state, int droneId) =>
        state.FindDrone(droneId) is { } drone
        && state.ItemsOnDrone(droneId, _editConfig).Count() < DroneCatalog.Get(drone.Type).Slots;

    /// <summary>The first drone with a free slot for an item of this kind, if drones carry it.</summary>
    private OwnedDrone? FreeDroneFor(HangarState state, ItemStats item) =>
        DroneCatalog.Carries(item.Category) ? state.Drones.FirstOrDefault(d => DroneHasFreeSlot(state, d.Id)) : null;

    private static CellZone ZoneOf(ItemStats item) => item.Slot switch
    {
        SlotKind.Laser => CellZone.Lasers,
        SlotKind.RocketLauncher => CellZone.RocketLauncher,
        SlotKind.MultiLauncher => CellZone.MultiLauncher,
        _ => CellZone.Generators,
    };

    private bool HasFreeSlot(HangarState state, ItemStats item) =>
        HangarRules.UsedSlots(state, state.ActiveShip, _editConfig, item) < HangarRules.SlotsFor(state.ActiveShip, item);

    private static string Bonus(int level) =>
        level > 0 ? $"; roket hasarı +%{(LoadoutMath.LevelFactor(level) - 1f) * 100:0}" : "";

    /// <summary>What an item adds, at <paramref name="level"/>.</summary>
    public static string ItemEffect(ItemStats item, int level)
    {
        var factor = LoadoutMath.LevelFactor(level);
        return item.Category switch
        {
            ItemCategory.Laser => $"{Math.Round(item.DamageMin * factor)}-{Math.Round(item.DamageMax * factor)} hasar",
            ItemCategory.Shield => $"+{Math.Round(item.Shield * factor):N0} kalkan",
            ItemCategory.Engine => $"+{item.Speed * factor:F1} m/s hız",
            ItemCategory.RocketLauncher => $"{item.ReloadMs / 1000f:0.#} sn'de bir güdümlü roket{Bonus(level)}",
            ItemCategory.MultiLauncher =>
                $"{item.Salvo} roketlik salvo, {item.ReloadMs / 1000f:0.#} sn'de bir roket doldurur{Bonus(level)}",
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
