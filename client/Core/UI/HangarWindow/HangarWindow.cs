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
/// <item><b>Gemiler</b>: the ships the player owns as cards; the selected one's values with its own equipment,
/// "Düzenle" (edit its layout in the equipment tab without flying it) and "Aktif Et" (fly it).</item>
/// <item><b>Donanım</b>: the layout of the ship edited (the active one unless "Düzenle" chose another). Every ship
/// has its own layout in each configuration, its drones and pet included. The configuration buttons (1, 2) choose
/// which configuration is shown and changed (C or the ship window switches the one in use). On the left the equipment in two tabs: "Gemi", one
/// foldable section per slot kind of the active ship (lasers, generators), and "Dronlar", one foldable section per
/// drone with its slots (lasers and shield generators) and a button to sell it, and "Pet", the pet's laser and
/// shield slots and its module slots (the inventory then shows the lasers and shields not on the pet and, in its own
/// section, the modules not fitted; modules move like items: dragged, double pressed or pressed). Above them "Tümünü Çıkar" empties the
/// shown configuration (ship and drones), "Kaydet" keeps where every item is and "Geri Yükle" puts them back. On the right
/// the inventory, a foldable section per item kind with the items not used in the shown configuration of this ship
/// (not on it, its drones or its pet; those it uses in the other configuration have a thin frame), strongest first:
/// an item is used once per ship and configuration. Items are a shared pool: what other ships do with an item does
/// not show here, it can be fitted to this one too. Drag an item between them, double press it, or pick it and use the
/// buttons below the inventory. Several items are picked with Ctrl (one more) and Shift (a range) and move together;
/// picked items can be sold too, once the password has unlocked selling for the session (ships are never sold).
/// Upgrades are in their own window.</item>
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

    private Label _message = null!;
    private TabContainer _tabs = null!;

    private GridContainer _shipGrid = null!;
    private ShipType? _selectedShip;
    private Label _shipName = null!;
    private GridContainer _shipStats = null!;
    private Button _useShip = null!;
    private Button _editShipButton = null!;
    private Label _activeLabel = null!;
    /// <summary>The ship whose layout the equipment tab shows and changes (null: the active ship).</summary>
    private ShipType? _editShip;
    /// <summary>The ship the equipment tab was last filled for (the commands' ship).</summary>
    private ShipType _shownShip;

    /// <summary>Columns of the slot and inventory grids, fitted to the window's width (see <see cref="FitColumns"/>).</summary>
    private int _slotColumns = 6;
    private int _inventoryColumns = 5;
    private Control _inventoryColumn = null!;
    private Control _equipmentColumn = null!;

    /// <summary>The configuration shown and changed in the equipment tab (not necessarily the one in use).</summary>
    private int _editConfig;
    private readonly Button[] _configButtons = new Button[HangarState.ConfigCount];
    private Label _configNote = null!;
    private VBoxContainer _inventorySections = null!;
    private readonly HashSet<ItemCategory> _foldedInventory = new();
    public static readonly ItemCategory[] InventoryCategories =
        [ItemCategory.Laser, ItemCategory.RocketLauncher, ItemCategory.MultiLauncher, ItemCategory.MineLayer, ItemCategory.Shield,
            ItemCategory.Engine, ItemCategory.Extra];
    private VBoxContainer _sections = null!;
    private readonly HashSet<CellZone> _folded = new();
    private readonly HashSet<int> _foldedDrones = new();
    private TabBar _equipmentTabs = null!;
    private const int ShipEquipmentTab = 0;
    private const int DroneEquipmentTab = 1;
    private const int PetEquipmentTab = 2;
    private Label _inventoryTitle = null!;
    /// <summary>The items picked in the grids, in the order they were picked.</summary>
    private readonly List<int> _picked = new();
    /// <summary>Where a Shift range starts: the item picked last on its own or with Ctrl.</summary>
    private int? _anchor;
    /// <summary>A plain press on one of several picked items: picks it alone when released without a drag.</summary>
    private int? _collapseTo;
    private Label _itemName = null!;
    private Label _itemInfo = null!;
    private Button _fitButton = null!;
    private Button _removeButton = null!;
    private Button _sellButton = null!;
    private ConfirmationDialog? _unlockDialog;
    private LineEdit _password = null!;
    private Action? _afterUnlock;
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

    /// <summary>Opens a tab: 0 ships, 1 equipment, 2 equipment with the drones shown, 3 with the pet shown.</summary>
    public void OpenTab(int tab)
    {
        if (tab is 2 or 3)
        {
            _equipmentTabs.CurrentTab = tab == 2 ? DroneEquipmentTab : PetEquipmentTab;
            tab = EquipmentTab;
        }
        if (tab >= 0 && tab < _tabs.GetTabCount()) _tabs.CurrentTab = tab;
        Open();
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        _editConfig = 0; // show the configuration in use first
        _editShip = null; // and the ship flown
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
        _editShipButton = UiKit.Button("Düzenle", OnEditShipPressed, 40);
        _editShipButton.TooltipText = "Bu geminin dizilimini (dronlar ve pet dahil) Donanım sekmesinde düzenler; gemiyi etkin etmez.";
        _useShip = UiKit.Button("Aktif Et", OnUseShipPressed, 40);
        var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        details.AddChild(_shipName);
        details.AddChild(_shipStats);
        details.AddChild(spacer);
        details.AddChild(_activeLabel);
        details.AddChild(_editShipButton);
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
        // Each ship has its own drone layout: the values are those it would fly with.
        var equipped = state.ItemsIn(selected, state.ActiveConfig).ToList();
        var droneItems = state.Items.Where(i => i.DroneIn(selected, state.ActiveConfig) is { } d && state.FindDrone(d) is not null);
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
        UiKit.AddStat(_shipStats, "Mayın bırakıcı slotu", $"{Fitted(SlotKind.MineLayer)} / {shown.MineLayerSlots}");
        UiKit.AddStat(_shipStats, "Ekstra slotu", $"{Fitted(SlotKind.Extra)} / {shown.ExtraSlots}");
        UiKit.AddStat(_shipStats, "Jeneratör slotu", $"{Fitted(SlotKind.Generator)} / {shown.GeneratorSlots}");
        UiKit.AddStat(_shipStats, "Dron", $"{state.Drones.Count} / {HangarRules.MaxDrones}");
        UiKit.AddStat(_shipStats, "Konfigürasyon", state.ActiveConfig.ToString());

        var isActive = state.ActiveShip == selected;
        _activeLabel.Visible = isActive;
        _useShip.Visible = !isActive;
        _useShip.Disabled = !_shownDocked;
        _useShip.TooltipText = _shownDocked ? "" : "Gemi yalnızca üs istasyonunda değiştirilir.";
    }

    /// <summary>Opens the selected ship's layout in the equipment tab (it need not be the one flown).</summary>
    private void OnEditShipPressed()
    {
        if (_selectedShip is not { } ship) return;
        _message.Text = "";
        _editShip = ship;
        _tabs.CurrentTab = EquipmentTab;
        Refresh();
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
        ShipType.Falcon => new Color(0.45f, 1f, 1f),
        ShipType.Titan => new Color(1f, 0.6f, 0.35f),
        ShipType.Admiral => new Color(1f, 0.9f, 0.5f),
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
        _equipmentColumn = left;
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
        var actions = UiKit.Row(6);
        _clearButton = UiKit.Button("Tümünü Çıkar", OnUnequipAllPressed);
        _saveButton = UiKit.Button("Kaydet", OnSaveLayoutPressed);
        _saveButton.TooltipText = "İki konfigürasyonda da her eşyanın nerede takılı olduğunu (bütün gemiler, dronları ve petleri) kaydeder.";
        _restoreButton = UiKit.Button("Geri Yükle", OnRestoreLayoutPressed);
        actions.AddChild(_clearButton);
        actions.AddChild(_saveButton);
        actions.AddChild(_restoreButton);
        left.AddChild(actions);
        _equipmentTabs = new TabBar { FocusMode = FocusModeEnum.None, ClipTabs = false };
        _equipmentTabs.AddTab("Gemi");
        _equipmentTabs.AddTab("Dronlar");
        _equipmentTabs.AddTab("Pet");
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
        _removeButton = UiKit.Button("Çıkar", OnRemovePressed);
        _removeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _sellButton = UiKit.Button("Sat", OnSellPressed);
        _sellButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        buttons.AddChild(_fitButton);
        buttons.AddChild(_removeButton);
        buttons.AddChild(_sellButton);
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
        if (_editShip is { } wanted && !state.Owns(wanted)) _editShip = null;
        var edited = _shownShip = _editShip ?? state.ActiveShip;
        _configNote.Text = edited == state.ActiveShip
            ? $"Kullanımda: {state.ActiveConfig}   "
            : $"Etkin değil · kullanımda: {state.ActiveConfig}   ";

        var ship = ShipCatalog.Get(edited);
        var onShip = Strongest(state.ItemsIn(edited, _editConfig)).ToList();
        _picked.RemoveAll(id => state.FindItem(id) is null);

        var anyFitted = state.Items.Any(i => i.IsTakenIn(edited, _editConfig));
        var showsPet = ShowsPet;
        _clearButton.Disabled = !_shownDocked || !anyFitted;
        _clearButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : $"{ship.Name} için konfigürasyon {_editConfig}'deki her şeyi çıkarır: gemi, dronlar ve pet (öbür gemiler kalır).";
        _restoreButton.Disabled = !_shownDocked || state.SavedLayout is null;
        _restoreButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : state.SavedLayout is null ? "Henüz kayıt yok; önce Kaydet'e bas."
            : "Eşyaları kaydedilen yerlerine geri takar (iki konfigürasyon, bütün gemiler, dronları ve petleri).";

        UiKit.Clear(_sections);
        _equipmentTabs.SetTabTitle(0, $"Gemi: {ship.Name}");
        _equipmentTabs.SetTabTitle(1, $"Dronlar ({state.Drones.Count}/{HangarRules.MaxDrones})");
        _equipmentTabs.SetTabTitle(2, state.Pet is { } owned ? $"Pet (Seviye {owned.Level})" : "Pet");
        if (showsPet)
            AddPetSections(state);
        else if (_equipmentTabs.CurrentTab == ShipEquipmentTab)
        {
            List<OwnedItem> In(SlotKind kind) => onShip.Where(i => ItemCatalog.Get(i.Type).Slot == kind).ToList();
            AddSection("Silahlar: Lazerler", CellZone.Lasers, ship.LaserSlots, In(SlotKind.Laser));
            AddSection("Silahlar: Roketatar", CellZone.RocketLauncher, ship.RocketLauncherSlots, In(SlotKind.RocketLauncher));
            AddSection("Silahlar: Çoklu Roketatar", CellZone.MultiLauncher, ship.MultiLauncherSlots, In(SlotKind.MultiLauncher));
            AddSection("Silahlar: Mayın Bırakıcı", CellZone.MineLayer, ship.MineLayerSlots, In(SlotKind.MineLayer));
            AddSection("Jeneratörler: Kalkan ve Hız", CellZone.Generators, ship.GeneratorSlots, In(SlotKind.Generator));
            AddSection("Ekstralar", CellZone.Extra, ship.ExtraSlots, In(SlotKind.Extra));
        }
        else
            AddDroneSections(state);

        // Items not used in this configuration of this ship (on it, its drones or its pet), by kind, strongest first;
        // those it uses in the other configuration have a frame. Other ships do not matter: the pool is shared.
        // On the pet tab: only the lasers and shield generators.
        UiKit.Clear(_inventorySections);
        var free = state.Items.Where(i => IsFree(state, i)).ToList();
        if (showsPet) free = free.Where(i => PetCatalog.Carries(ItemCatalog.Get(i.Type).Category)).ToList();
        var spareModules = showsPet && state.Pet is { } owner ? owner.Modules.Where(m => !owner.Fitted.Contains(m)).ToList() : [];
        _inventoryTitle.Text = $"Envanter ({free.Count + spareModules.Count})";
        foreach (var category in InventoryCategories)
        {
            if (showsPet && !PetCatalog.Carries(category)) continue;
            AddInventorySection(category, Strongest(free.Where(i => ItemCatalog.Get(i.Type).Category == category)).ToList());
        }
        if (showsPet && state.Pet is { } pet) AddModuleInventory(pet, spareModules);

        FillItemDetail(state);
        ForwardDrops(_equipmentColumn, inventory: false);
        ForwardDrops(_inventoryColumn, inventory: true);
    }

    /// <summary>
    /// Items dropped anywhere on a side count, not only on a slot: on the equipment they are fitted (to the ship or,
    /// on the drones tab, to the drones with room), on the inventory they come off. Pet modules too, on the pet tab.
    /// </summary>
    private void ForwardDrops(Control root, bool inventory)
    {
        if (root is ItemCell || root.HasMeta(ModuleMeta)) return; // they handle drops themselves
        root.SetDragForwarding(
            Callable.From((Vector2 _) => default(Variant)),
            Callable.From((Vector2 _, Variant data) => CanDropOnSide(inventory, data)),
            Callable.From((Vector2 _, Variant data) => DropOnSide(inventory, data)));
        foreach (var child in root.GetChildren())
            if (child is Control control) ForwardDrops(control, inventory);
    }

    private bool CanDropOnSide(bool inventory, Variant data)
    {
        if (DraggedModule(data) is { } module)
            return _shownDocked && ShowsPet && _hangar.State?.Pet is { } pet && pet.Fitted.Contains(module) == inventory
                   && (inventory || pet.Fitted.Count < PetCatalog.ModuleSlots(pet.Level));
        return ItemCell.DraggedItems(data) is { } ids && CanDrop(inventory ? CellZone.Inventory : CellZone.Lasers, 0, ids);
    }

    private void DropOnSide(bool inventory, Variant data)
    {
        if (DraggedModule(data) is { } module)
        {
            if (CanDropOnSide(inventory, data)) FitModule(module, !inventory);
            return;
        }
        if (ItemCell.DraggedItems(data) is { } ids) Drop(inventory ? CellZone.Inventory : CellZone.Lasers, 0, ids);
    }

    /// <summary>Marks a pet module's cell (it has its own drag and drop) and names its drag data's key.</summary>
    private const string ModuleMeta = "pet_module";

    private static PetModule? DraggedModule(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey(ModuleMeta)
            ? (PetModule)dict[ModuleMeta].AsInt32()
            : null;

    private void FitModule(PetModule module, bool fit)
    {
        _message.Text = "";
        _hangar.Send(HangarActionType.FitPetModule, (int)module, fit ? 1 : 0);
    }

    /// <summary>The inventory's module section on the pet tab: the modules owned but not fitted.</summary>
    private void AddModuleInventory(OwnedPet pet, List<PetModule> spare)
    {
        var section = Foldable($"Modüller   ({spare.Count})", _foldedDrones.Contains(PetModulesInventoryFold),
            folded => Remember(_foldedDrones, PetModulesInventoryFold, folded));
        var content = UiKit.Column(4);
        var grid = new GridContainer { Columns = _inventoryColumns };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        var slots = PetCatalog.ModuleSlots(pet.Level);
        foreach (var module in spare) grid.AddChild(ModuleCell(module, false, pet, slots));
        for (var i = spare.Count; i < Math.Max(_inventoryColumns, spare.Count); i++)
            grid.AddChild(new Panel { CustomMinimumSize = new Vector2(ItemCell.CellSize, ItemCell.CellSize) });
        content.AddChild(grid);
        if (pet.Modules.Count == 0)
            content.AddChild(UiKit.Label("Modülün yok; mağazanın Pet ▸ Modüller bölümünden alabilirsin.", 12, UiStyle.TextDim, wrap: true));
        section.AddChild(content);
        _inventorySections.AddChild(section);
    }

    /// <summary>Whether the shown tab uses the item: on the pet tab the pet, otherwise the ship shown or one of its drones.</summary>
    private bool InUse(HangarState state, OwnedItem item) =>
        ShowsPet ? item.IsOnPet(_shownShip, _editConfig) : OnShipOrDrone(item);

    /// <summary>On the ship shown or one of its drones (not its pet) in the shown configuration.</summary>
    private bool OnShipOrDrone(OwnedItem item) => item.FitOn(_shownShip, _editConfig) is { Pet: false };

    /// <summary>Whether the item is unused in the shown configuration of the ship shown (it is in the inventory and can be fitted).</summary>
    private bool IsFree(HangarState state, OwnedItem item) => !item.IsTakenIn(_shownShip, _editConfig);

    /// <summary>The pet's laser and shield slots and its module slots.</summary>
    private void AddPetSections(HangarState state)
    {
        if (state.Pet is not { } pet)
        {
            _sections.AddChild(UiKit.Label("Petin yok. Mağazanın Pet bölümünden alabilirsin (B).", 13, UiStyle.TextDim));
            return;
        }
        var onPet = Strongest(state.ItemsOnPet(_shownShip, _editConfig)).ToList();
        List<OwnedItem> Of(ItemCategory category) => onPet.Where(i => ItemCatalog.Get(i.Type).Category == category).ToList();
        AddSection("Pet: Lazerler", CellZone.Pet, PetCatalog.LaserSlots(pet.Level), Of(ItemCategory.Laser), PetLasersFold);
        AddSection("Pet: Kalkan Jeneratörleri", CellZone.Pet, PetCatalog.ShieldSlots(pet.Level), Of(ItemCategory.Shield), PetShieldsFold);

        var slots = PetCatalog.ModuleSlots(pet.Level);
        var section = Foldable($"Pet: Modüller   ({pet.Fitted.Count}/{slots})", _foldedDrones.Contains(PetModulesFold),
            folded => Remember(_foldedDrones, PetModulesFold, folded));
        var grid = new GridContainer { Columns = _slotColumns };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var module in pet.Fitted) grid.AddChild(ModuleCell(module, true, pet, slots));
        for (var i = pet.Fitted.Count; i < slots; i++)
            grid.AddChild(new Panel { CustomMinimumSize = new Vector2(ItemCell.CellSize, ItemCell.CellSize), TooltipText = "Boş modül slotu" });
        section.AddChild(grid);
        _sections.AddChild(section);
    }

    // Keys of the pet's foldable sections (kept with the drones', which are positive drone ids).
    private const int PetLasersFold = -1;
    private const int PetShieldsFold = -2;
    private const int PetModulesFold = -3;
    private const int PetModulesInventoryFold = -4;

    /// <summary>
    /// A pet module as a cell: a press (or a double press) fits it into a free slot or takes it out, and it can be
    /// dragged to the other side (at the station).
    /// </summary>
    private Button ModuleCell(PetModule module, bool fitted, OwnedPet pet, int slots)
    {
        var name = PetCatalog.ModuleName(module).Replace(" modülü", "");
        var cell = new Button
        {
            Text = name,
            Icon = UiStyle.Icon("Pet"),
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Top,
            CustomMinimumSize = new Vector2(ItemCell.CellSize, ItemCell.CellSize),
            FocusMode = FocusModeEnum.None,
            Disabled = !_shownDocked || (!fitted && pet.Fitted.Count >= slots),
        };
        cell.AddThemeFontSizeOverride("font_size", 10);
        cell.AddThemeConstantOverride("icon_max_width", 34);
        var tint = module switch
        {
            PetModule.Defense => UiStyle.Accent,
            PetModule.Collect => UiStyle.Good,
            _ => UiStyle.Bad,
        };
        cell.AddThemeColorOverride("icon_normal_color", fitted ? tint : tint with { A = 0.45f });
        cell.AddThemeColorOverride("icon_hover_color", tint.Lightened(0.2f));
        cell.TooltipText = $"{PetCatalog.ModuleName(module)}\n{PetCatalog.ModuleText(module)}\n" +
                           (!_shownDocked ? "Yalnızca üs istasyonunda takılıp çıkarılır."
                               : fitted ? "Basınca çıkarılır." : pet.Fitted.Count >= slots ? "Boş modül slotu yok." : "Basınca takılır.");
        cell.Pressed += () => FitModule(module, !fitted);
        cell.SetMeta(ModuleMeta, (int)module);
        var inventory = !fitted; // the side the cell is on
        cell.SetDragForwarding(
            Callable.From((Vector2 _) =>
            {
                if (!_shownDocked) return default;
                var preview = new TextureRect
                {
                    Texture = UiStyle.Icon("Pet"),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(36, 36),
                    Modulate = tint,
                };
                cell.SetDragPreview(preview);
                return new Godot.Collections.Dictionary { [ModuleMeta] = (int)module };
            }),
            Callable.From((Vector2 _, Variant data) => CanDropOnSide(inventory, data)),
            Callable.From((Vector2 _, Variant data) => DropOnSide(inventory, data)));
        return cell;
    }

    /// <summary>A foldable section per drone with its slots (lasers and shield generators).</summary>
    private void AddDroneSections(HangarState state)
    {
        if (state.Drones.Count == 0)
        {
            _sections.AddChild(UiKit.Label("Dronun yok.", 13, UiStyle.TextDim));
            return;
        }
        for (var n = 0; n < state.Drones.Count; n++)
        {
            var drone = state.Drones[n];
            var index = n;
            var kind = DroneCatalog.Get(drone.Type);
            var items = Strongest(state.ItemsOnDrone(drone.Id, _shownShip, _editConfig)).ToList();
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
            content.AddChild(sell);
            section.AddChild(content);
            _sections.AddChild(section);
        }
    }

    private void AskToSell(OwnedDrone drone, int index, long price)
    {
        var id = drone.Id;
        WithSellingUnlocked(() => Confirm(
            $"{index + 1}. {DroneCatalog.Get(drone.Type).Name} dronunu {price:N0} krediye satmak istiyor musun?\n" +
            "Üstündeki eşyalar envantere döner.", () =>
            {
                _message.Text = "";
                _hangar.Send(HangarActionType.SellDrone, id);
            }));
    }

    /// <summary>
    /// Runs <paramref name="then"/> once selling is unlocked: the first time in a session the password is asked
    /// (the account API checks it and the zone server unlocks selling until the player logs out).
    /// </summary>
    private void WithSellingUnlocked(Action then)
    {
        if (_hangar.SellUnlocked)
        {
            then();
            return;
        }
        if (_unlockDialog is null)
        {
            _unlockDialog = new ConfirmationDialog { Title = "Satış kilidi", OkButtonText = "Kilidi Aç", CancelButtonText = "Vazgeç" };
            var column = UiKit.Column(6);
            column.AddChild(UiKit.Label("Satış için şifreni gir. Oturum boyunca bir kez sorulur."));
            _password = new LineEdit { Secret = true, PlaceholderText = "Şifre", CustomMinimumSize = new Vector2(280, 0) };
            _password.TextSubmitted += OnPasswordSubmitted;
            column.AddChild(_password);
            _unlockDialog.AddChild(column);
            _unlockDialog.Confirmed += SubmitPassword;
            AddChild(_unlockDialog);
        }
        _afterUnlock = then;
        _password.Text = "";
        _unlockDialog.PopupCentered();
        _password.GrabFocus();
    }

    private void OnPasswordSubmitted(string text)
    {
        _unlockDialog?.Hide();
        SubmitPassword();
    }

    private async void SubmitPassword()
    {
        var then = _afterUnlock;
        _afterUnlock = null;
        var password = _password.Text;
        _password.Text = "";
        if (password.Length == 0 || then is null) return;
        var error = await _hangar.UnlockSelling(password);
        if (error is not null) _message.Text = error;
        else then(); // the unlock reaches the server before the sale: they go in order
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
            // Only what the other configuration uses on this ship (or on the drones and pet, which fly with every
            // ship): an item fitted to other ships there is free on this one.
            // Only what this ship uses in the other configuration (on it, its drones or its pet) is framed.
            if (item is not null) cell.InOtherConfig = item.IsTakenIn(_shownShip, 3 - _editConfig);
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
    public static IEnumerable<OwnedItem> Strongest(IEnumerable<OwnedItem> items) =>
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

    public static string CategoryName(ItemCategory category) => category switch
    {
        ItemCategory.Laser => "Lazerler",
        ItemCategory.Shield => "Kalkanlar",
        ItemCategory.Engine => "Hız Jeneratörleri",
        ItemCategory.RocketLauncher => "Roketatarlar",
        ItemCategory.MultiLauncher => "Çoklu Roketatarlar",
        ItemCategory.MineLayer => "Mayın Bırakıcılar",
        ItemCategory.Extra => "Ekstralar",
        _ => category.ToString(),
    };

    private void AddSection(string title, CellZone zone, int slots, List<OwnedItem> items, int? foldKey = null)
    {
        var section = foldKey is { } key
            ? Foldable($"{title}   ({items.Count}/{slots})", _foldedDrones.Contains(key), folded => Remember(_foldedDrones, key, folded))
            : Foldable($"{title}   ({items.Count}/{slots})", _folded.Contains(zone), folded => Remember(_folded, zone, folded));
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
        cell.Selected = item is not null && _picked.Contains(item.Id);
        cell.Pressed += OnCellPressed;
        cell.Released += OnCellReleased;
        cell.DoublePressed += OnCellDoublePressed;
        cell.DragItems = DraggedWith;
        cell.CanAccept = (target, ids) => CanDrop(target.Zone, target.DroneId, ids);
        cell.Accepted = (target, ids) => Drop(target.Zone, target.DroneId, ids);
        return cell;
    }

    /// <summary>
    /// Picks items like a file list: a plain press picks one, Ctrl adds or drops one, Shift picks the range from the
    /// last one picked (within the same side: inventory or equipment).
    /// </summary>
    private void OnCellPressed(ItemCell cell)
    {
        _collapseTo = null;
        if (cell.Item is not { } item)
        {
            _picked.Clear();
            _anchor = null;
        }
        else if (cell.ShiftHeld && _anchor is { } anchor && SideCells(cell) is var side
                 && side.FindIndex(c => c.Item!.Id == anchor) is var from and >= 0)
        {
            var to = side.IndexOf(cell);
            if (!cell.CtrlHeld) _picked.Clear();
            foreach (var picked in side.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1))
                if (!_picked.Contains(picked.Item!.Id)) _picked.Add(picked.Item.Id);
        }
        else if (cell.CtrlHeld)
        {
            if (!_picked.Remove(item.Id)) _picked.Add(item.Id);
            _anchor = item.Id;
        }
        else if (_picked.Count > 1 && _picked.Contains(item.Id))
            _collapseTo = item.Id; // perhaps the start of dragging them all
        else
            PickOnly(item.Id);
        ShowPicked();
    }

    private void OnCellReleased(ItemCell cell)
    {
        if (_collapseTo is not { } id || cell.Item?.Id != id) return;
        PickOnly(id);
        ShowPicked();
    }

    private void PickOnly(int id)
    {
        _collapseTo = null;
        _picked.Clear();
        _picked.Add(id);
        _anchor = id;
    }

    private void ShowPicked()
    {
        foreach (var other in AllCells()) other.Selected = other.Item is not null && _picked.Contains(other.Item.Id);
        if (_hangar.State is { } state) FillItemDetail(state);
    }

    /// <summary>The cells with items on the same side as <paramref name="cell"/>, in the order shown.</summary>
    private List<ItemCell> SideCells(ItemCell cell) =>
        Cells(cell.Zone == CellZone.Inventory ? _inventorySections : _sections).Where(c => c.Item is not null).ToList();

    /// <summary>A drag carries the picked items of its side if it starts on one of them, else just its own.</summary>
    private IReadOnlyList<int> DraggedWith(ItemCell cell)
    {
        if (cell.Item is not { } item) return [];
        if (!_picked.Contains(item.Id)) return [item.Id];
        return SideCells(cell).Select(c => c.Item!.Id).Where(_picked.Contains).ToList();
    }

    private void OnCellDoublePressed(ItemCell cell)
    {
        if (cell.Item is not { } item) return;
        PickOnly(item.Id);
        ShowPicked();
        FitOrRemove(item);
    }

    private bool CanDrop(CellZone zone, int droneId, IReadOnlyList<int> ids) =>
        _shownDocked && _hangar.State is { } state && Takes(state, zone, ids).Count > 0;

    /// <summary>Dragged items let go on a side: fitted or taken off together (one packet).</summary>
    private void Drop(CellZone zone, int droneId, IReadOnlyList<int> ids)
    {
        if (_hangar.State is not { } state) return;
        _collapseTo = null;
        _message.Text = "";
        var taken = Takes(state, zone, ids);
        var action = ShowsPet ? (zone == CellZone.Inventory ? HangarActionType.UnequipPet : HangarActionType.EquipPet)
            : zone == CellZone.Inventory ? HangarActionType.Unequip
            : ShowsDrones ? HangarActionType.EquipDrone
            : HangarActionType.Equip;
        _hangar.SendBulk(action, taken, _editConfig, droneId, _shownShip);
    }

    private bool ShowsDrones => _equipmentTabs.CurrentTab == DroneEquipmentTab;

    private bool ShowsPet => _equipmentTabs.CurrentTab == PetEquipmentTab;

    /// <summary>
    /// Which of the dragged items a side takes: the inventory those in use; the equipment those not in use, while
    /// there is room (on the drones tab all drones together, on the ship each kind of slot).
    /// </summary>
    private List<int> Takes(HangarState state, CellZone zone, IReadOnlyList<int> ids)
    {
        var items = ids.Select(state.FindItem).OfType<OwnedItem>().ToList();
        if (zone == CellZone.Inventory)
            return items.Where(i => InUse(state, i)).Select(i => i.Id).ToList();
        var free = items.Where(i => IsFree(state, i));
        return ShowsPet ? FitsOnPet(state, free) : ShowsDrones ? FitsOnDrones(state, free) : FitsOnShip(state, free);
    }

    /// <summary>The lasers and shield generators that fit into the pet's free slots.</summary>
    private List<int> FitsOnPet(HangarState state, IEnumerable<OwnedItem> items)
    {
        if (state.Pet is not { } pet) return [];
        var room = new Dictionary<ItemCategory, int>();
        var fits = new List<int>();
        foreach (var item in items)
        {
            var category = ItemCatalog.Get(item.Type).Category;
            if (!PetCatalog.Carries(category)) continue;
            if (!room.TryGetValue(category, out var free))
                free = PetCatalog.SlotsFor(category, pet.Level)
                       - state.ItemsOnPet(_shownShip, _editConfig).Count(i => ItemCatalog.Get(i.Type).Category == category);
            if (free <= 0) continue;
            room[category] = free - 1;
            fits.Add(item.Id);
        }
        return fits;
    }

    /// <summary>The items drones carry, as many as the drones have free slots in all.</summary>
    private List<int> FitsOnDrones(HangarState state, IEnumerable<OwnedItem> items)
    {
        var room = state.Drones.Sum(d => DroneCatalog.Get(d.Type).Slots - state.ItemsOnDrone(d.Id, _shownShip, _editConfig).Count());
        return items.Where(i => DroneCatalog.Carries(ItemCatalog.Get(i.Type).Category))
            .Take(Math.Max(room, 0)).Select(i => i.Id).ToList();
    }

    /// <summary>The items that fit into the shown ship's free slots, each kind of slot filled in turn.</summary>
    private List<int> FitsOnShip(HangarState state, IEnumerable<OwnedItem> items)
    {
        var room = new Dictionary<SlotKind, int>();
        var fits = new List<int>();
        foreach (var item in items)
        {
            var stats = ItemCatalog.Get(item.Type);
            if (!room.TryGetValue(stats.Slot, out var free))
                free = HangarRules.SlotsFor(_shownShip, stats) - HangarRules.UsedSlots(state, _shownShip, _editConfig, stats);
            if (free <= 0) continue;
            room[stats.Slot] = free - 1;
            fits.Add(item.Id);
        }
        return fits;
    }

    private void FillItemDetail(HangarState state)
    {
        var picked = _picked.Select(state.FindItem).OfType<OwnedItem>().ToList();
        if (picked.Count == 0)
        {
            _itemName.Text = "";
            _itemInfo.Text = "";
            _fitButton.Visible = _removeButton.Visible = _sellButton.Visible = false;
            return;
        }

        if (picked.Count == 1)
        {
            var item = picked[0];
            var stats = ItemCatalog.Get(item.Type);
            _itemName.Text = item.Level > 0 ? $"{stats.Name} +{item.Level}" : stats.Name;
            _itemInfo.Text = ItemEffect(stats, item.Level);
        }
        else
        {
            _itemName.Text = $"{picked.Count} eşya seçili";
            _itemInfo.Text = "";
        }

        var used = picked.Count(i => InUse(state, i));
        var free = picked.Count(i => IsFree(state, i));
        var why = _shownDocked ? "" : "Yalnızca üs istasyonunda.";
        _fitButton.Visible = free > 0;
        _fitButton.Text = picked.Count > 1 ? $"Tak ({free})" : "Tak";
        _fitButton.Disabled = !_shownDocked;
        _fitButton.TooltipText = why;
        _removeButton.Visible = used > 0;
        _removeButton.Text = picked.Count > 1 ? $"Çıkar ({used})" : "Çıkar";
        _removeButton.Disabled = !_shownDocked;
        _removeButton.TooltipText = why;
        _sellButton.Visible = true;
        _sellButton.Text = picked.Count > 1 ? $"Sat ({picked.Count})" : "Sat";
    }

    private void OnFitPressed()
    {
        if (_hangar.State is not { } state) return;
        var free = _picked.Select(state.FindItem).OfType<OwnedItem>().Where(i => IsFree(state, i)).ToList();
        if (free.Count == 1 && !ShowsDrones && !ShowsPet)
        {
            FitOrRemove(free[0]);
            return;
        }
        _message.Text = "";
        if (ShowsPet)
        {
            _hangar.SendBulk(HangarActionType.EquipPet, FitsOnPet(state, free), _editConfig, 0, _shownShip);
            return;
        }
        var fits = ShowsDrones ? FitsOnDrones(state, free) : FitsOnShip(state, free);
        _hangar.SendBulk(ShowsDrones ? HangarActionType.EquipDrone : HangarActionType.Equip, fits, _editConfig, 0, _shownShip);
    }

    private void OnRemovePressed()
    {
        if (_hangar.State is not { } state) return;
        _message.Text = "";
        var used = _picked.Select(state.FindItem).OfType<OwnedItem>().Where(i => InUse(state, i)).Select(i => i.Id).ToList();
        _hangar.SendBulk(ShowsPet ? HangarActionType.UnequipPet : HangarActionType.Unequip, used, _editConfig, 0, _shownShip);
    }

    /// <summary>Sells the picked items for half their price (Eter items in Eter), after the password and a question.</summary>
    private void OnSellPressed()
    {
        if (_hangar.State is not { } state) return;
        var items = _picked.Select(state.FindItem).OfType<OwnedItem>().ToList();
        if (items.Count == 0) return;
        var ids = items.Select(i => i.Id).ToList();
        var worth = items.GroupBy(i => ItemCatalog.Get(i.Type).Currency)
            .Select(group => UiKit.Money(group.Sum(HangarRules.SellPrice), group.Key));
        var what = items.Count == 1 ? ItemCatalog.Get(items[0].Type).Name : $"{items.Count} eşyayı";
        WithSellingUnlocked(() => Confirm($"{what} {string.Join(" + ", worth)} karşılığında satmak istiyor musun?\n" +
                                          "Satılan eşya geri alınamaz.", () =>
        {
            _message.Text = "";
            _hangar.SendBulk(HangarActionType.SellItem, ids);
        }));
    }

    private void OnUnequipAllPressed()
    {
        _message.Text = "";
        _hangar.Send(HangarActionType.UnequipAll, 0, _editConfig, 0, _shownShip);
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
        if (ShowsPet)
        {
            if (item.IsOnPet(_shownShip, _editConfig)) _hangar.Send(HangarActionType.UnequipPet, item.Id, _editConfig, 0, _shownShip);
            else if (IsFree(state, item) && FitsOnPet(state, [item]).Count > 0)
                _hangar.Send(HangarActionType.EquipPet, item.Id, _editConfig, 0, _shownShip);
            return;
        }
        if (OnShipOrDrone(item))
            _hangar.Send(HangarActionType.Unequip, item.Id, _editConfig, 0, _shownShip);
        else if (!IsFree(state, item))
            return; // on the pet: it comes off there
        else if (HasFreeSlot(state, stats))
            _hangar.Send(HangarActionType.Equip, item.Id, _editConfig, 0, _shownShip);
        else if (FreeDroneFor(state, stats) is { } drone)
            _hangar.Send(HangarActionType.EquipDrone, item.Id, _editConfig, drone.Id, _shownShip);
        // no free slot: nothing happens
    }

    private IEnumerable<ItemCell> AllCells() => Cells(_inventorySections).Concat(Cells(_sections));

    private static IEnumerable<ItemCell> Cells(Node node) =>
        node.GetChildren().SelectMany(child => child is ItemCell cell ? [cell] : Cells(child));

    private bool DroneHasFreeSlot(HangarState state, int droneId) =>
        state.FindDrone(droneId) is { } drone
        && state.ItemsOnDrone(droneId, _shownShip, _editConfig).Count() < DroneCatalog.Get(drone.Type).Slots;

    /// <summary>The first drone with a free slot for an item of this kind, if drones carry it.</summary>
    private OwnedDrone? FreeDroneFor(HangarState state, ItemStats item) =>
        DroneCatalog.Carries(item.Category) ? state.Drones.FirstOrDefault(d => DroneHasFreeSlot(state, d.Id)) : null;

    private static CellZone ZoneOf(ItemStats item) => item.Slot switch
    {
        SlotKind.Laser => CellZone.Lasers,
        SlotKind.RocketLauncher => CellZone.RocketLauncher,
        SlotKind.MultiLauncher => CellZone.MultiLauncher,
        SlotKind.MineLayer => CellZone.MineLayer,
        SlotKind.Extra => CellZone.Extra,
        _ => CellZone.Generators,
    };

    private bool HasFreeSlot(HangarState state, ItemStats item) =>
        HangarRules.UsedSlots(state, _shownShip, _editConfig, item) < HangarRules.SlotsFor(_shownShip, item);

    private static string Bonus(int level) =>
        level > 0 ? $"; roket hasarı +%{(LoadoutMath.LevelFactor(level) - 1f) * 100:0}" : "";

    /// <summary>What an item adds, at <paramref name="level"/>.</summary>
    public static string ItemEffect(ItemStats item, int level)
    {
        var factor = LoadoutMath.LevelFactor(level);
        return item.Category switch
        {
            ItemCategory.Laser => $"{Math.Round(item.DamageMin * factor)}-{Math.Round(item.DamageMax * factor)} hasar",
            ItemCategory.Shield => $"+{Math.Round(item.Shield * factor):N0} kalkan, hasarın %{item.Absorb * 100:0}'ini emer",
            ItemCategory.Engine => $"+{item.Speed * factor:F1} m/s hız",
            ItemCategory.RocketLauncher => $"{item.ReloadMs / 1000f:0.#} sn'de bir güdümlü roket{Bonus(level)}",
            ItemCategory.MultiLauncher =>
                $"{item.Salvo} roketlik salvo, {item.ReloadMs / 1000f:0.#} sn'de bir roket doldurur{Bonus(level)}",
            ItemCategory.Extra => $"Kullanınca {HangarRules.TeleportDelayMs / 1000} sn sonra en yakın üssüne ışınlar; " +
                                  $"{item.ReloadMs / 1000} sn'de bir",
            ItemCategory.MineLayer => $"{item.ReloadMs / 1000f:0.#} sn'de bir mayın" +
                                      (level > 0 ? $"; mayın hasarı +%{(factor - 1f) * 100:0}" : ""),
            _ => "",
        };
    }

    // ---- Both ----

    private void Refresh()
    {
        if (!Visible) return;
        _shownDocked = _isDocked();
        if (_hangar?.State is not { } state) return;
        if (_tabs.CurrentTab == ShipsTab) FillShips(state);
        else FillEquipment(state);
    }
}
