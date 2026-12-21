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
/// The hangar (H): the player's ships and their equipment. Opens anywhere to look; changes are made only at the
/// station (the server checks again and the window shows its refusals). It has two pages, no tabs:
/// <list type="bullet">
/// <item><b>Ships</b> (the window opens on it): the ships the player owns as cards; the selected one's values with its
/// own equipment, "Aktif Et" (fly it; greyed on the ship flown) and under it "Düzenle", which opens its equipment
/// page (the ship need not be the one flown). The buttons never move.</item>
/// <item><b>Equipment</b> of the ship being edited, with a back button in the top left corner to the ships. Every
/// ship has its own layout in each configuration, its drones and pet included. The configuration buttons (1, 2) in
/// the top right choose which configuration is shown and changed (C or the ship window switches the one in use). On the left the equipment in three tabs: "Gemi", one
/// foldable section per slot kind (lasers, generators…), "Dronlar", one foldable section per drone with its slots
/// (lasers and shield generators) and a button to sell it, and "Pet", the pet's laser and shield slots and its module
/// slots, which look like any other slot but take only pet modules (modules move like items: dragged, double pressed
/// or picked and the button). Above them "Tümünü Çıkar" empties the ship
/// (ship, drones, pet and the pet's modules), "Kaydet" keeps where every item is and "Geri Yükle" puts them back. On
/// the right the inventory, the same on every tab: a foldable section per item kind with the items this ship does not
/// use in the shown configuration (not on it, its drones or its pet; those it uses in the other configuration have a
/// thin frame), strongest first, and one with the pet modules not fitted. Items are a shared pool: what other ships do with an item does not show here,
/// it can be fitted to this one too. Drag items between the sides, double press them, or pick them and use the
/// buttons below the inventory. A press picks one item (and drops what was picked), Ctrl one more, Shift every item
/// like it (same kind and level, on its side; picked when the button comes up); Shift and a drag draws a box that picks
/// everything it touches, items and pet modules alike (with Ctrl too, in addition to those picked). Picked items move
/// together, a double press on one of them fits or takes off all of them, each into a slot of its own kind, and they
/// can be sold, once the password has unlocked selling for the session (ships are never sold).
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
    private Control _shipsPage = null!;
    private Control _equipmentPage = null!;
    /// <summary>The page shown (<see cref="ShipsTab"/> or <see cref="EquipmentTab"/>).</summary>
    private int _page = ShipsTab;
    /// <summary>The page (and equipment tab) the next opening shows (<see cref="OpenTab"/>); null: the ships.</summary>
    private int? _pendingPage;
    private Label _equipmentTitle = null!;

    private GridContainer _shipGrid = null!;
    private ShipType? _selectedShip;
    private Label _shipName = null!;
    private GridContainer _shipStats = null!;
    private Button _useShip = null!;
    private Button _editShipButton = null!;
    /// <summary>The ship whose layout the equipment page shows and changes (null: the active ship).</summary>
    private ShipType? _editShip;
    /// <summary>The ship the equipment tab was last filled for (the commands' ship).</summary>
    private ShipType _shownShip;
    /// <summary>The configuration shown and changed on the equipment page (not necessarily the one in use; 0: that one).</summary>
    private int _editConfig;
    private readonly Button[] _configButtons = new Button[HangarState.ConfigCount];
    private Label _configNote = null!;

    /// <summary>Columns of the slot and inventory grids, fitted to the window's width (see <see cref="FitColumns"/>).</summary>
    private int _slotColumns = 6;
    private int _inventoryColumns = 5;
    private Control _inventoryColumn = null!;
    private Control _equipmentColumn = null!;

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
    /// <summary>
    /// What is picked in the grids, in the order picked, by <see cref="ItemCell.Key"/>: item ids, and pet modules as
    /// negative keys.
    /// </summary>
    private readonly List<int> _picked = new();
    /// <summary>A press with Shift on this cell: picks every item like it when the button comes up, unless a box was drawn.</summary>
    private ItemCell? _shiftPress;
    /// <summary>A plain press on one of several picked items: picks it alone when released without a drag.</summary>
    private int? _collapseTo;
    /// <summary>The items picked before a press collapsed them to one, and when: a double press brings them back.</summary>
    private List<int> _collapsedFrom = new();
    private ulong _collapsedAtMs;
    /// <summary>A box being drawn to pick items: where it started, on which side, and its rectangle on the screen.</summary>
    private Vector2? _boxFrom;
    /// <summary>Where the last mouse event was (see <see cref="_Input"/>).</summary>
    private Vector2 _pointer;
    private bool _boxInventory;
    private bool _boxAdds;
    private Panel _box = null!;
    private List<int> _boxBase = new();
    private ScrollContainer _sectionsScroll = null!;
    private ScrollContainer _inventoryScroll = null!;
    /// <summary>A press must move this far (px) to draw a box rather than be a click.</summary>
    private const float BoxThreshold = 5f;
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


        _shipsPage = BuildShipsTab();
        _shipsPage.SizeFlagsVertical = SizeFlags.ExpandFill;
        main.AddChild(_shipsPage);
        _equipmentPage = BuildEquipmentTab();
        _equipmentPage.SizeFlagsVertical = SizeFlags.ExpandFill;
        main.AddChild(_equipmentPage);
        ShowPage(ShipsTab);

        // A refusal or a hint floats over the bottom of the window while there is one: it takes no room, so the
        // panels reach the window's bottom edge.
        _message = UiKit.Label("", 14, UiStyle.Bad);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.MouseFilter = MouseFilterEnum.Ignore;
        _message.TopLevel = true;
        _message.Visible = false;
        _message.AddThemeStyleboxOverride("normal", UiStyle.Box(UiStyle.WindowBack with { A = 0.95f },
            UiStyle.Bad with { A = 0.7f }, radius: 4, marginX: 12, marginY: 6));
        AddChild(_message);

        // The box drawn to pick items, over everything, letting the mouse through.
        _box = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = false, TopLevel = true };
        _box.AddThemeStyleboxOverride("panel", UiStyle.Box(UiStyle.Amber with { A = 0.12f }, UiStyle.Amber with { A = 0.8f }));
        AddChild(_box);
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

    /// <summary>
    /// Opens on a page: 0 ships, 1 the active ship's equipment, 2 its equipment with the drones shown, 3 with the pet
    /// shown.
    /// </summary>
    public void OpenTab(int tab)
    {
        if (tab is 2 or 3)
        {
            _equipmentTabs.CurrentTab = tab == 2 ? DroneEquipmentTab : PetEquipmentTab;
            tab = EquipmentTab;
        }
        else if (tab == EquipmentTab) _equipmentTabs.CurrentTab = ShipEquipmentTab;
        _pendingPage = tab == EquipmentTab ? EquipmentTab : ShipsTab;
        Open();
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        _editShip = null; // the ship flown first
        _editConfig = 0; // in the configuration in use
        ShowPage(_pendingPage ?? ShipsTab);
        _pendingPage = null;
    }

    /// <summary>Shows the ships or the equipment page.</summary>
    private void ShowPage(int page)
    {
        _page = page;
        _shipsPage.Visible = page == ShipsTab;
        _equipmentPage.Visible = page == EquipmentTab;
        EndBox();
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (Visible && _isDocked() != _shownDocked) Refresh();
        PlaceMessage();
    }

    /// <summary>The message box, while there is a message: centered near the window's bottom edge.</summary>
    private void PlaceMessage()
    {
        _message.Visible = Visible && _message.Text.Length > 0;
        if (!_message.Visible) return;
        _message.ResetSize();
        var size = _message.GetCombinedMinimumSize();
        var rect = GetGlobalRect();
        _message.Size = size;
        _message.GlobalPosition = new Vector2(rect.Position.X + (rect.Size.X - size.X) / 2f, rect.End.Y - size.Y - 14f);
    }

    // ---- Picking with a box ----

    /// <summary>
    /// A press with Shift on the equipment or the inventory (anywhere but a section's title, a button or a scroll bar,
    /// an item too) starts a box; dragging it picks everything it touches on that side, items and modules (with Ctrl,
    /// in addition to those picked). Let go without a drag it is a press: on an item, every item like it.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        base._Input(@event);
        if (!Visible || _page != EquipmentTab) return;
        // The pointer as the event has it (not asked from the system), in this window's canvas.
        if (@event is InputEventMouse mouse) _pointer = GetCanvasTransform().AffineInverse() * mouse.Position;
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, ShiftPressed: true } press:
                StartBox(press.CtrlPressed || press.MetaPressed);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (_box.Visible) PickInBox(final: true);
                else if (_shiftPress is { } pressed && IsInstanceValid(pressed)) PickAlike(pressed);
                _shiftPress = null;
                EndBox();
                break;
            case InputEventMouseMotion when _boxFrom is { } from:
                if (!_box.Visible && _pointer.DistanceTo(from) < BoxThreshold) break;
                if (GetViewport().GuiIsDragging())
                {
                    EndBox(); // an item is being dragged instead
                    break;
                }
                _box.Visible = true;
                PickInBox(final: false);
                break;
        }
    }

    private void StartBox(bool adds)
    {
        var mouse = _pointer;
        bool Inside(Control area) => area.IsVisibleInTree() && area.GetGlobalRect().HasPoint(mouse);
        var inventory = Inside(_inventoryScroll);
        if (!inventory && !Inside(_sectionsScroll)) return;
        // Only on this window (not on another one over it), and not where the press does something else: titles fold,
        // buttons press, scroll bars scroll. The margins of a section around its grid are fine.
        var hovered = GetViewport().GuiGetHoveredControl();
        if (hovered is null || !IsAncestorOf(hovered)) return;
        var free = hovered switch
        {
            FoldableContainer section => !section.Folded && section.GetChildCount() > 0
                                         && section.GetChild(0) is Control content
                                         && mouse.Y >= content.GetGlobalRect().Position.Y,
            BaseButton or ScrollBar => false,
            _ => true,
        };
        if (!free) return;
        _boxFrom = mouse;
        _boxInventory = inventory;
        _boxAdds = adds;
        _boxBase = adds ? _picked.ToList() : new List<int>();
    }

    private void EndBox()
    {
        _boxFrom = null;
        if (_box is not null) _box.Visible = false;
    }

    /// <summary>Shows the box and picks the items of its side it touches (within the visible part of the list).</summary>
    private void PickInBox(bool final)
    {
        if (_boxFrom is not { } from) return;
        var to = _pointer;
        var rect = new Rect2(from, Vector2.Zero).Expand(to);
        _box.Position = rect.Position;
        _box.Size = rect.Size;
        var area = (_boxInventory ? _inventoryScroll : _sectionsScroll).GetGlobalRect().Intersection(rect);
        var touched = Cells(_boxInventory ? _inventorySections : _sections)
            .Where(c => c.IsFilled && c.IsVisibleInTree() && c.GetGlobalRect().Intersects(area))
            .Select(c => c.Key);
        _picked.Clear();
        _picked.AddRange(_boxBase);
        foreach (var id in touched)
            if (!_picked.Contains(id)) _picked.Add(id);
        _collapseTo = null;
        if (final) ShowPicked();
        else
            foreach (var cell in AllCells()) cell.Selected = IsPicked(cell);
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
        _inventoryColumn.CustomMinimumSize = new Vector2(InventoryWidth(inventory), 0);
        _shipGrid.Columns = Mathf.Clamp((int)((usable - 320) / 140), 1, 8);
        if (inventory == _inventoryColumns && slots == _slotColumns) return;
        _inventoryColumns = inventory;
        _slotColumns = slots;
        Refresh(); // the grids are built with the new columns
    }

    /// <summary>
    /// The inventory column's width for <paramref name="columns"/> cells: the grid exactly, with its section's margins
    /// and the scroll bar when it shows, so the cells fill the panel without a gap on the right.
    /// </summary>
    private float InventoryWidth(int columns)
    {
        var grid = columns * CellStep - 4; // no gap after the last cell
        var section = GetThemeStylebox("panel", "FoldableContainer").GetMinimumSize().X;
        var scroll = _inventoryScroll.GetThemeStylebox("panel").GetMinimumSize().X;
        var bar = _inventoryScroll.GetVScrollBar();
        if (bar.Visible) scroll += bar.GetCombinedMinimumSize().X + _inventoryScroll.GetThemeConstant("scrollbar_v_separation");
        return Mathf.Ceil(grid + section + scroll);
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    // ---- Ships ----

    private Control BuildShipsTab()
    {
        var tab = UiKit.Row(10);

        _shipGrid = new GridContainer { Columns = 3 };
        _shipGrid.AddThemeConstantOverride("h_separation", 8);
        _shipGrid.AddThemeConstantOverride("v_separation", 8);
        var left = UiKit.Inset(UiKit.Scroll(_shipGrid));
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tab.AddChild(left);

        var details = UiKit.Column(8);
        _shipName = UiKit.Label("", 20, UiStyle.Heading);
        _shipStats = UiKit.StatGrid();
        _useShip = UiKit.Button("Aktif Et", OnUseShipPressed, 40);
        _editShipButton = UiKit.Button("Düzenle", OnEditShipPressed, 40);
        _editShipButton.TooltipText = "Bu geminin dizilimini (dronlar ve pet dahil) düzenler; gemiyi etkin etmez.";
        var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        details.AddChild(_shipName);
        details.AddChild(_shipStats);
        details.AddChild(spacer);
        // Always both, in the same places: Aktif Et above, Düzenle below.
        details.AddChild(_useShip);
        details.AddChild(_editShipButton);
        var right = UiKit.Inset(details, 12);
        right.CustomMinimumSize = new Vector2(300, 0);
        tab.AddChild(right);
        return tab;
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
        _useShip.Text = isActive ? "✔ Etkin" : "Aktif Et";
        _useShip.Disabled = isActive || !_shownDocked;
        _useShip.TooltipText = isActive ? "Şu an bu gemiyle uçuyorsun."
            : _shownDocked ? "" : "Gemi yalnızca üs istasyonunda değiştirilir.";
    }

    /// <summary>Opens the selected ship's equipment page (it need not be the one flown).</summary>
    private void OnEditShipPressed()
    {
        if (_selectedShip is not { } ship) return;
        _message.Text = "";
        _editShip = ship;
        _picked.Clear();
        ShowPage(EquipmentTab);
    }

    /// <summary>Back to the ships, with the ship edited selected.</summary>
    private void OnBackPressed()
    {
        _message.Text = "";
        _selectedShip = _shownShip;
        ShowPage(ShipsTab);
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

    private Control BuildEquipmentTab()
    {
        var tab = UiKit.Row(10);

        var left = UiKit.Column(6);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _equipmentColumn = left;
        var top = UiKit.Row(8);
        var back = UiKit.Button("◂ Gemiler", OnBackPressed, 30);
        back.TooltipText = "Gemilere dön";
        top.AddChild(back);
        _equipmentTitle = UiKit.Label("Ekipman", 16, UiStyle.Heading);
        _equipmentTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _equipmentTitle.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_equipmentTitle);
        _configNote = UiKit.Label("", 13, UiStyle.TextDim);
        _configNote.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_configNote);
        for (var i = 0; i < HangarState.ConfigCount; i++)
        {
            var config = i + 1;
            var button = UiKit.Button(config.ToString(), () => ShowConfig(config), 30);
            button.ToggleMode = true;
            button.CustomMinimumSize = new Vector2(38, 30);
            button.TooltipText = $"Konfigürasyon {config}: göstermek ve düzenlemek için bas (kullanımdakini değiştirmez)";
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
        _sectionsScroll = UiKit.Scroll(_sections);
        left.AddChild(_sectionsScroll);
        tab.AddChild(left);

        var right = UiKit.Column(6);
        _inventoryColumn = right;
        right.CustomMinimumSize = new Vector2(_inventoryColumns * CellStep, 0); // exact once laid out (FitColumns)
        _inventoryTitle = UiKit.Label("Envanter", 16, UiStyle.Heading);
        right.AddChild(_inventoryTitle);
        _inventorySections = UiKit.Column(6);
        _inventoryScroll = UiKit.Scroll(_inventorySections);
        _inventoryScroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        // The scroll bar takes room when it shows: the column widens (or narrows) by it.
        _inventoryScroll.GetVScrollBar().VisibilityChanged += () => _inventoryColumn.CustomMinimumSize =
            new Vector2(InventoryWidth(_inventoryColumns), 0);
        right.AddChild(_inventoryScroll);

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
        return tab;
    }

    private void FillEquipment(HangarState state)
    {
        if (_editShip is { } wanted && !state.Owns(wanted)) _editShip = null;
        var edited = _shownShip = _editShip ?? state.ActiveShip;
        if (!HangarState.IsValidConfig(_editConfig)) _editConfig = state.ActiveConfig;
        for (var i = 0; i < _configButtons.Length; i++) _configButtons[i].SetPressedNoSignal(i + 1 == _editConfig);
        _configNote.Text = $"Kullanımda: {state.ActiveConfig}";
        var ship = ShipCatalog.Get(edited);
        _equipmentTitle.Text = edited == state.ActiveShip ? $"Ekipman: {ship.Name}" : $"Ekipman: {ship.Name} (etkin değil)";

        var onShip = Strongest(state.ItemsIn(edited, _editConfig)).ToList();
        _picked.RemoveAll(key => key > 0 ? state.FindItem(key) is null
            : state.Pet is not { } owner || !owner.Modules.Contains((PetModule)(-key)));

        var anyFitted = state.Items.Any(i => i.IsTakenIn(edited, _editConfig)) || state.Pet is { Fitted.Count: > 0 };
        var showsPet = ShowsPet;
        _clearButton.Disabled = !_shownDocked || !anyFitted;
        _clearButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : $"{ship.Name} için konfigürasyon {_editConfig}'deki her şeyi çıkarır: gemi, dronlar, pet ve petin modülleri (öbür gemiler kalır).";
        _restoreButton.Disabled = !_shownDocked || state.SavedLayout is null;
        _restoreButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : state.SavedLayout is null ? "Henüz kayıt yok; önce Kaydet'e bas."
            : "Eşyaları kaydedilen yerlerine geri takar (iki konfigürasyonda da bütün gemiler, dronları ve petleri).";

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

        // Everything this ship does not use (on it, its drones or its pet), by kind, strongest first, whichever tab
        // is shown; the pet's modules not fitted too. Other ships do not matter: the pool is shared.
        UiKit.Clear(_inventorySections);
        var free = state.Items.Where(i => IsFree(state, i)).ToList();
        var spareModules = state.Pet is { } owner ? owner.Modules.Where(m => !owner.Fitted.Contains(m)).ToList() : [];
        _inventoryTitle.Text = $"Envanter ({free.Count + spareModules.Count})";
        foreach (var category in InventoryCategories)
            AddInventorySection(category, Strongest(free.Where(i => ItemCatalog.Get(i.Type).Category == category)).ToList());
        if (state.Pet is { } pet) AddModuleInventory(pet, spareModules);

        FillItemDetail(state);
        ForwardDrops(_equipmentColumn, inventory: false);
        ForwardDrops(_inventoryColumn, inventory: true);
    }

    /// <summary>
    /// Items dropped anywhere on a side count, not only on a slot: on the equipment they are fitted (to the ship or,
    /// on the drones tab, to the drones with room), on the inventory they come off. Pet modules too (into the pet's module slots, from any tab).
    /// </summary>
    private void ForwardDrops(Control root, bool inventory)
    {
        if (root is ItemCell) return; // cells handle drops themselves
        root.SetDragForwarding(
            Callable.From((Vector2 _) => default(Variant)),
            Callable.From((Vector2 _, Variant data) => CanDropOnSide(inventory, data)),
            Callable.From((Vector2 _, Variant data) => DropOnSide(inventory, data)));
        foreach (var child in root.GetChildren())
            if (child is Control control) ForwardDrops(control, inventory);
    }

    private bool CanDropOnSide(bool inventory, Variant data) =>
        ItemCell.DraggedItems(data) is { } keys && CanDrop(inventory ? CellZone.Inventory : CellZone.Lasers, 0, keys);

    private void DropOnSide(bool inventory, Variant data)
    {
        if (ItemCell.DraggedItems(data) is { } keys) Drop(inventory ? CellZone.Inventory : CellZone.Lasers, 0, keys);
    }

    /// <summary>Fits pet modules into free slots (as many as there is room for) or takes them out, one command each.</summary>
    private void FitModules(IReadOnlyCollection<PetModule> modules, bool fit)
    {
        if (modules.Count == 0) return;
        if (!_shownDocked)
        {
            _message.Text = "Donanım yalnızca üs istasyonunda değiştirilir.";
            return;
        }
        if (fit && _hangar.State?.Pet is { } pet && pet.Fitted.Count >= PetCatalog.ModuleSlots(pet.Level))
        {
            _message.Text = "Boş modül slotu yok.";
            return;
        }
        _message.Text = "";
        foreach (var module in modules) _hangar.Send(HangarActionType.FitPetModule, (int)module, fit ? 1 : 0);
    }

    /// <summary>The inventory's module section (on every tab): the pet modules owned but not fitted.</summary>
    private void AddModuleInventory(OwnedPet pet, List<PetModule> spare)
    {
        var section = Foldable($"Modüller   ({spare.Count})", _foldedDrones.Contains(PetModulesInventoryFold),
            folded => Remember(_foldedDrones, PetModulesInventoryFold, folded));
        var content = UiKit.Column(4);
        var grid = new GridContainer { Columns = _inventoryColumns };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var module in spare) grid.AddChild(ModuleCell(module, false));
        var cells = Math.Max(_inventoryColumns, (spare.Count + _inventoryColumns - 1) / _inventoryColumns * _inventoryColumns);
        for (var i = spare.Count; i < cells; i++) grid.AddChild(MakeCell(CellZone.Inventory, null));
        content.AddChild(grid);
        if (pet.Modules.Count == 0)
            content.AddChild(UiKit.Label("Modülün yok; mağazanın Pet ▸ Modüller bölümünden alabilirsin.", 12, UiStyle.TextDim, wrap: true));
        section.AddChild(content);
        _inventorySections.AddChild(section);
    }

    /// <summary>Whether the shown tab uses the item: on the pet tab the pet, otherwise the ship shown or one of its drones.</summary>
    private bool InUse(HangarState state, OwnedItem item) =>
        ShowsPet ? item.IsOnPet(_shownShip, _editConfig) : OnShipOrDrone(item);

    /// <summary>On the ship shown or one of its drones (not its pet), in the shown configuration.</summary>
    private bool OnShipOrDrone(OwnedItem item) => item.FitOn(_shownShip, _editConfig) is { Pet: false };

    /// <summary>Whether the ship shown does not use the item in the shown configuration (it is in the inventory and can be fitted).</summary>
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
        foreach (var module in pet.Fitted) grid.AddChild(ModuleCell(module, true));
        for (var i = pet.Fitted.Count; i < slots; i++)
        {
            var empty = MakeCell(CellZone.Pet, null);
            empty.TooltipText = "Boş modül slotu (pet modülü takılır)";
            grid.AddChild(empty);
        }
        section.AddChild(grid);
        _sections.AddChild(section);
    }

    // Keys of the pet's foldable sections (kept with the drones', which are positive drone ids).
    private const int PetLasersFold = -1;
    private const int PetShieldsFold = -2;
    private const int PetModulesFold = -3;
    private const int PetModulesInventoryFold = -4;

    /// <summary>
    /// A pet module as a slot like any other: a press picks it (the button below fits or takes it out), a double press
    /// fits it into a free slot or takes it out, and it can be dragged to the other side (at the station).
    /// </summary>
    private ItemCell ModuleCell(PetModule module, bool fitted)
    {
        var cell = MakeCell(fitted ? CellZone.Pet : CellZone.Inventory, null, module);
        cell.TooltipText += !_shownDocked ? "\nYalnızca üs istasyonunda takılıp çıkarılır."
            : fitted ? "\nÇift basınca çıkarılır." : "\nÇift basınca takılır.";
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
        _picked.Clear();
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

    private ItemCell MakeCell(CellZone zone, OwnedItem? item, PetModule? module = null)
    {
        var cell = module is { } m ? ItemCell.CreateModule(zone, m) : ItemCell.Create(zone, item);
        cell.DragEnabled = _shownDocked;
        cell.Selected = IsPicked(cell);
        cell.Pressed += OnCellPressed;
        cell.Released += OnCellReleased;
        cell.DoublePressed += OnCellDoublePressed;
        cell.DragItems = DraggedWith;
        cell.CanAccept = (target, keys) => CanDrop(target.Zone, target.DroneId, keys);
        cell.Accepted = (target, keys) => Drop(target.Zone, target.DroneId, keys);
        return cell;
    }

    private bool IsPicked(ItemCell cell) => cell.IsFilled && _picked.Contains(cell.Key);

    /// <summary>
    /// Picks: a plain press picks one (dropping the others), Ctrl adds or drops one; Shift waits for the release (see
    /// <see cref="_Input"/>: a drag draws a box instead). A plain press on one of several picked waits for the release
    /// too: it may start dragging them all or be the first of a double press.
    /// </summary>
    private void OnCellPressed(ItemCell cell)
    {
        _collapseTo = null;
        if (cell.ShiftHeld)
        {
            _shiftPress = cell; // picks on release, unless a box is drawn
            return;
        }
        if (!cell.IsFilled)
        {
            if (cell.CtrlHeld) return;
            _picked.Clear();
        }
        else if (cell.CtrlHeld)
        {
            if (!_picked.Remove(cell.Key)) _picked.Add(cell.Key);
        }
        else if (_picked.Count > 1 && _picked.Contains(cell.Key))
            _collapseTo = cell.Key; // perhaps the start of dragging them all
        else
            PickOnly(cell.Key);
        ShowPicked();
    }

    /// <summary>Shift and a press let go without a box: every item like this one on its side (a module: itself).</summary>
    private void PickAlike(ItemCell cell)
    {
        if (!cell.CtrlHeld) _picked.Clear();
        if (cell.Item is { } item)
        {
            foreach (var like in SideCells(cell).Where(c => c.Item is { } other && other.Type == item.Type && other.Level == item.Level))
                if (!_picked.Contains(like.Key)) _picked.Add(like.Key);
        }
        else if (cell.IsFilled && !_picked.Contains(cell.Key)) _picked.Add(cell.Key);
        ShowPicked();
    }

    private void OnCellReleased(ItemCell cell)
    {
        if (_collapseTo is not { } key || cell.Key != key) return;
        // Kept a moment: the press may be the first of a double press on the whole group.
        _collapsedFrom = _picked.ToList();
        _collapsedAtMs = Time.GetTicksMsec();
        PickOnly(key);
        ShowPicked();
    }

    /// <summary>A double press within this (ms) of a press that collapsed the picked group acts on the whole group.</summary>
    private const ulong GroupDoublePressMs = 600;

    private void PickOnly(int key)
    {
        _collapseTo = null;
        _picked.Clear();
        _picked.Add(key);
    }

    private void ShowPicked()
    {
        foreach (var other in AllCells()) other.Selected = IsPicked(other);
        if (_hangar.State is { } state) FillItemDetail(state);
    }

    /// <summary>The filled cells (items and modules) on the same side as <paramref name="cell"/>, in the order shown.</summary>
    private List<ItemCell> SideCells(ItemCell cell) =>
        Cells(cell.Zone == CellZone.Inventory ? _inventorySections : _sections).Where(c => c.IsFilled).ToList();

    /// <summary>A drag carries what is picked on its side if it starts on one of them, else just its own.</summary>
    private IReadOnlyList<int> DraggedWith(ItemCell cell)
    {
        if (!cell.IsFilled) return [];
        if (!_picked.Contains(cell.Key)) return [cell.Key];
        return SideCells(cell).Select(c => c.Key).Where(_picked.Contains).ToList();
    }

    /// <summary>
    /// A double press fits or takes off what it is on, or, on one of several picked, all of them: those in the
    /// inventory are fitted (each into a slot of its own kind), those in the equipment taken off.
    /// </summary>
    private void OnCellDoublePressed(ItemCell cell)
    {
        if (!cell.IsFilled) return;
        var key = cell.Key;
        if (_picked.Count <= 1 && _collapsedFrom.Count > 1 && _collapsedFrom.Contains(key)
            && Time.GetTicksMsec() - _collapsedAtMs <= GroupDoublePressMs)
        {
            _picked.Clear();
            _picked.AddRange(_collapsedFrom); // the first press of the double press only collapsed the group
        }
        _collapsedFrom.Clear();
        if (_picked.Count > 1 && _picked.Contains(key))
        {
            ShowPicked();
            if (cell.Zone == CellZone.Inventory) OnFitPressed();
            else OnRemovePressed();
            return;
        }
        PickOnly(key);
        ShowPicked();
        if (cell.Module is { } module)
        {
            if (cell.Zone != CellZone.Inventory) FitModules([module], false);
            else if (!ShowsDrones) FitModules([module], true); // drones take no modules: it stays where it is
        }
        else if (cell.Item is { } item) FitOrRemove(item);
    }

    private static IEnumerable<PetModule> ModulesIn(IEnumerable<int> keys) =>
        keys.Select(ItemCell.ModuleOf).OfType<PetModule>();

    private static List<OwnedItem> ItemsIn(HangarState state, IEnumerable<int> keys) =>
        keys.Where(k => k > 0).Select(state.FindItem).OfType<OwnedItem>().ToList();

    private bool CanDrop(CellZone zone, int droneId, IReadOnlyList<int> keys) =>
        _shownDocked && _hangar.State is { } state
                     && (Takes(state, zone, keys).Count > 0 || ModulesTaken(state, zone, keys).Count > 0);

    /// <summary>Dragged items and modules let go on a side: fitted (each into its own kind of slot) or taken off.</summary>
    private void Drop(CellZone zone, int droneId, IReadOnlyList<int> keys)
    {
        if (_hangar.State is not { } state) return;
        _collapseTo = null;
        _message.Text = "";
        var modules = ModulesTaken(state, zone, keys);
        if (zone == CellZone.Inventory)
            _hangar.SendBulk(ShowsPet ? HangarActionType.UnequipPet : HangarActionType.Unequip, Takes(state, zone, keys), _editConfig, 0, _shownShip);
        else
            FitItems(state, ItemsIn(state, keys).Where(i => IsFree(state, i)).ToList(), droneId);
        FitModules(modules, zone != CellZone.Inventory);
    }

    /// <summary>
    /// Which of the dragged pet modules a side takes (they go into the pet's module slots, from the ship tab too, never
    /// from the drones tab): the inventory those fitted, the equipment those not fitted, while there are free slots.
    /// </summary>
    private List<PetModule> ModulesTaken(HangarState state, CellZone zone, IEnumerable<int> keys)
    {
        if (state.Pet is not { } pet) return [];
        var modules = ModulesIn(keys).Where(pet.Modules.Contains);
        if (zone == CellZone.Inventory) return modules.Where(pet.Fitted.Contains).ToList();
        if (ShowsDrones) return []; // drones take no modules
        var room = PetCatalog.ModuleSlots(pet.Level) - pet.Fitted.Count;
        return modules.Where(m => !pet.Fitted.Contains(m)).Take(Math.Max(room, 0)).ToList();
    }

    private bool ShowsDrones => _equipmentTabs.CurrentTab == DroneEquipmentTab;

    private bool ShowsPet => _equipmentTabs.CurrentTab == PetEquipmentTab;

    /// <summary>
    /// Which of the dragged items a side takes: the inventory those in use; the equipment those not in use, while
    /// there is room, each into a slot of its own kind (see <see cref="FitItems"/>).
    /// </summary>
    private List<int> Takes(HangarState state, CellZone zone, IReadOnlyList<int> keys)
    {
        var items = ItemsIn(state, keys);
        if (zone == CellZone.Inventory)
            return items.Where(i => InUse(state, i)).Select(i => i.Id).ToList();
        return FitPlan(state, items.Where(i => IsFree(state, i)).ToList()).SelectMany(step => step.Ids).ToList();
    }

    /// <summary>
    /// Where free items go, each into a slot of its own kind: on the pet tab the pet's, on the drones tab the
    /// drones', on the ship tab the ship's. What the shown tab cannot take stays where it is, without a word.
    /// </summary>
    private List<(HangarActionType Action, List<int> Ids)> FitPlan(HangarState state, List<OwnedItem> free)
    {
        if (ShowsPet) return [(HangarActionType.EquipPet, FitsOnPet(state, free))];
        if (ShowsDrones) return [(HangarActionType.EquipDrone, FitsOnDrones(state, free))];
        return [(HangarActionType.Equip, FitsOnShip(state, free))];
    }

    /// <summary>Whether the shown tab takes this kind of item at all (room aside): the pet and the drones only some.</summary>
    private bool TabTakes(OwnedItem item) =>
        ShowsPet ? PetCatalog.Carries(ItemCatalog.Get(item.Type).Category)
        : !ShowsDrones || DroneCatalog.Carries(ItemCatalog.Get(item.Type).Category);

    /// <summary>Fits free items, each into a slot of its own kind (one packet per kind of place).</summary>
    private void FitItems(HangarState state, List<OwnedItem> free, int droneId = 0)
    {
        foreach (var (action, ids) in FitPlan(state, free))
            if (ids.Count > 0)
                _hangar.SendBulk(action, ids, _editConfig, action == HangarActionType.EquipDrone ? droneId : 0, _shownShip);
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
        var picked = ItemsIn(state, _picked);
        var pet = state.Pet;
        var modules = pet is null ? [] : ModulesIn(_picked).Where(pet.Modules.Contains).ToList();
        var count = picked.Count + modules.Count;
        if (count == 0)
        {
            _itemName.Text = "";
            _itemInfo.Text = "";
            _fitButton.Visible = _removeButton.Visible = _sellButton.Visible = false;
            return;
        }

        if (count == 1 && picked.Count == 1)
        {
            var item = picked[0];
            var stats = ItemCatalog.Get(item.Type);
            _itemName.Text = item.Level > 0 ? $"{stats.Name} +{item.Level}" : stats.Name;
            _itemInfo.Text = ItemEffect(stats, item.Level);
        }
        else if (count == 1)
        {
            _itemName.Text = PetCatalog.ModuleName(modules[0]);
            _itemInfo.Text = PetCatalog.ModuleText(modules[0]);
        }
        else
        {
            _itemName.Text = $"{count} eşya seçili";
            _itemInfo.Text = "";
        }

        var used = picked.Count(i => InUse(state, i)) + modules.Count(m => pet!.Fitted.Contains(m));
        var free = picked.Count(i => IsFree(state, i) && TabTakes(i))
                   + (ShowsDrones ? 0 : modules.Count(m => !pet!.Fitted.Contains(m)));
        var why = _shownDocked ? "" : "Yalnızca üs istasyonunda.";
        _fitButton.Visible = free > 0;
        _fitButton.Text = count > 1 ? $"Tak ({free})" : "Tak";
        _fitButton.Disabled = !_shownDocked;
        _fitButton.TooltipText = why;
        _removeButton.Visible = used > 0;
        _removeButton.Text = count > 1 ? $"Çıkar ({used})" : "Çıkar";
        _removeButton.Disabled = !_shownDocked;
        _removeButton.TooltipText = why;
        // Modules are not sold.
        _sellButton.Visible = picked.Count > 0;
        _sellButton.Text = picked.Count > 1 ? $"Sat ({picked.Count})" : "Sat";
    }

    /// <summary>Fits what is picked and free, each into a slot of its own kind; pet modules into free module slots.</summary>
    private void OnFitPressed()
    {
        if (_hangar.State is not { } state) return;
        var free = ItemsIn(state, _picked).Where(i => IsFree(state, i)).ToList();
        var modules = ModulesTaken(state, CellZone.Pet, _picked);
        if (free.Count == 1 && modules.Count == 0 && !ShowsDrones && !ShowsPet)
        {
            FitOrRemove(free[0]); // one item: to a drone when the ship has no room
            return;
        }
        _message.Text = "";
        FitItems(state, free);
        FitModules(modules, true);
    }

    private void OnRemovePressed()
    {
        if (_hangar.State is not { } state) return;
        _message.Text = "";
        var used = ItemsIn(state, _picked).Where(i => InUse(state, i)).Select(i => i.Id).ToList();
        if (used.Count > 0)
            _hangar.SendBulk(ShowsPet ? HangarActionType.UnequipPet : HangarActionType.Unequip, used, _editConfig, 0, _shownShip);
        FitModules(ModulesTaken(state, CellZone.Inventory, _picked), false);
    }

    /// <summary>Sells the picked items for half their price (Eter items in Eter), after the password and a question.</summary>
    private void OnSellPressed()
    {
        if (_hangar.State is not { } state) return;
        var items = ItemsIn(state, _picked);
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
            if (item.IsOnPet(_shownShip, _editConfig))
            {
                _hangar.Send(HangarActionType.UnequipPet, item.Id, _editConfig, 0, _shownShip);
                return;
            }
            // What the pet does not carry stays where it is.
            if (IsFree(state, item) && FitsOnPet(state, [item]).Count > 0)
                _hangar.Send(HangarActionType.EquipPet, item.Id, _editConfig, 0, _shownShip);
            return;
        }
        if (OnShipOrDrone(item))
            _hangar.Send(HangarActionType.Unequip, item.Id, _editConfig, 0, _shownShip);
        else if (!IsFree(state, item))
            return; // on the pet: it comes off there
        else if (ShowsDrones)
        {
            // Only to a drone; what drones do not carry stays where it is.
            if (FreeDroneFor(state, stats) is { } carrier)
                _hangar.Send(HangarActionType.EquipDrone, item.Id, _editConfig, carrier.Id, _shownShip);
        }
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
        if (_page == ShipsTab) FillShips(state);
        else FillEquipment(state);
    }
}
