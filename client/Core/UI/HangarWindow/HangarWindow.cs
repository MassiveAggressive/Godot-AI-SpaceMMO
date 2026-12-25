using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The hangar (H): the player's ships and their equipment. Opens anywhere to look; changes are made only at the
/// station (the server checks again and the window shows its refusals). It has two pages, no tabs:
/// <list type="bullet">
/// <item><b>Ships</b> (the window opens on it): the ships the player owns as cards (several of a model are numbered); the selected one's values with its
/// own equipment, "Aktif Et" (fly it; greyed on the ship flown) and under it "Düzenle", which opens its equipment
/// page (the ship need not be the one flown). The buttons never move. Under the cards, the last ships lost, each with a
/// button that buys it again with everything that was on it.</item>
/// <item><b>Equipment</b> of the ship being edited, with a back button in the top left corner to the ships. Every
/// ship has one layout of its own, its drones and pet included. On the left the equipment in three tabs: "Gemi", the
/// ship's weapon slots in the order they were filled, under bars of the power and CPU in use: items come online in that
/// order while the ship feeds them, the rest are marked offline and do nothing (<see cref="Fitting"/>); "Dronlar", one foldable section per drone put with this ship, with its slots (lasers) and
/// buttons to take it off the ship or sell it (those drone control does not let fly are marked), and under them the other drones in the hangar, to put with it, and "Pet",
/// where the pet is put with this ship or taken off (a ship needs neither drones nor the pet), with the pet's laser slots and its module slots, which look like any other slot but take only pet modules (modules move like items: dragged, double pressed
/// or picked and the button). Above them "Tümünü Çıkar" empties the ship
/// (ship, drones, pet and the pet's modules), "Kaydet" keeps where every item is and "Geri Yükle" puts them back. On
/// the right the inventory, the same on every tab: a foldable section per item kind with the items this ship does not
/// use (not on it, its drones or its pet), strongest first, and one with the pet modules not fitted. Items are a shared pool: what other ships do with an item does not show here,
/// it can be fitted to this one too. Drag items between the sides, double press them, or pick them and use the
/// buttons below the inventory. A press picks one item (and drops what was picked), Ctrl one more, Shift every item
/// like it (same model, on its side; picked when the button comes up); Shift and a drag draws a box that picks
/// everything it touches, items and pet modules alike (with Ctrl too, in addition to those picked). Picked items move
/// together, a double press on one of them fits or takes off all of them, each into a slot of its own kind, and they
/// can be sold, once the password has unlocked selling for the session (ships are never sold).
/// Items get stronger with the pilot's mastery of their model.</item>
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
    private Control _lossPanel = null!;
    private VBoxContainer _lossRows = null!;
    private ShipId? _selectedShip;
    private Label _shipName = null!;
    private VBoxContainer _shipBonuses = null!;
    private GridContainer _shipStats = null!;
    private Button _useShip = null!;
    private Button _editShipButton = null!;
    /// <summary>The ship whose layout the equipment page shows and changes (null: the active ship).</summary>
    private ShipId? _editShip;
    /// <summary>The ship the equipment tab was last filled for (the commands' ship).</summary>
    private ShipId _shownShip;

    /// <summary>Columns of the slot and inventory grids, fitted to the window's width (see <see cref="FitColumns"/>).</summary>
    private int _slotColumns = 6;
    private int _inventoryColumns = 5;
    private Control _inventoryColumn = null!;
    private Control _equipmentColumn = null!;

    private VBoxContainer _inventorySections = null!;
    private readonly HashSet<ItemCategory> _foldedInventory = new();
    public static readonly ItemCategory[] InventoryCategories =
        [ItemCategory.Laser, ItemCategory.RocketLauncher, ItemCategory.MiningLaser, ItemCategory.CrystalCutter];
    private VBoxContainer _sections = null!;
    private readonly HashSet<CellZone> _folded = new();
    private readonly HashSet<int> _foldedDrones = new();
    private TabBar _equipmentTabs = null!;
    private const int ShipEquipmentTab = 0;
    private const int DroneEquipmentTab = 1;
    private const int PetEquipmentTab = 2;
    private bool _placingTabs; // the tab changes while the page is being filled: not to fill it again
    private int? _followTab; // shown once it is there: its first drone or the pet was just put with the ship
    private Label _inventoryTitle = null!;
    private Control _fittingPanel = null!;
    private ProgressBar _powerBar = null!;
    private Label _powerText = null!;
    private ProgressBar _cpuBar = null!;
    private Label _cpuText = null!;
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
            UiStyle.Bad with { A = 0.7f }, marginX: 12, marginY: 6));
        AddChild(_message);

        // The box drawn to pick items, over everything, letting the mouse through.
        _box = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = false, TopLevel = true };
        _box.AddThemeStyleboxOverride("panel", UiStyle.Box(UiStyle.Accent with { A = 0.12f }, UiStyle.Accent with { A = 0.8f }));
        AddChild(_box);
    }

    /// <summary>Connects the window to the player's hangar and to the HUD's "at the station" check.</summary>
    public void Setup(PlayerHangar hangar, Func<bool> isDocked)
    {
        _hangar = hangar;
        _isDocked = isDocked;
        _hangar.Changed += OnHangarChanged;
        _hangar.Refused += ShowMessage;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is null) return;
        _hangar.Changed -= OnHangarChanged;
        _hangar.Refused -= ShowMessage;
    }

    /// <summary>
    /// Opens on a page: 0 ships, 1 the active ship's equipment, 2 its equipment with the drones shown, 3 with the pet
    /// shown (the ship's own tab when it has no drones or no pet).
    /// </summary>
    public void OpenTab(int tab)
    {
        _followTab = null;
        if (tab is 2 or 3)
        {
            _editShip = null; // the ship flown: whether it has the tab is asked of it, not of the one edited before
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
        _followTab = null; // what it waited for was refused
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
        left.SizeFlagsVertical = SizeFlags.ExpandFill;
        var ships = UiKit.Column(8);
        ships.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ships.AddChild(left);
        _lossRows = UiKit.Column(6);
        _lossPanel = UiKit.Inset(_lossRows, 10);
        ships.AddChild(_lossPanel);
        tab.AddChild(ships);

        var details = UiKit.Column(8);
        _shipName = UiKit.Label("", 20, UiStyle.Heading);
        _shipStats = UiKit.StatGrid();
        _useShip = UiKit.Button("Aktif Et", OnUseShipPressed, 30);
        _editShipButton = UiKit.Button("Düzenle", OnEditShipPressed, 30);
        _editShipButton.TooltipText = "Bu geminin dizilimini (dronlar ve pet dahil) düzenler; gemiyi etkin etmez.";
        details.AddChild(_shipName);
        details.AddChild(_shipStats);
        _shipBonuses = UiKit.Column(3);
        var bonuses = UiKit.Scroll(_shipBonuses);
        bonuses.SizeFlagsVertical = SizeFlags.ExpandFill;
        details.AddChild(bonuses);
        // Always both, in the same places: Aktif Et above, Düzenle below.
        details.AddChild(_useShip);
        details.AddChild(_editShipButton);
        var right = UiKit.Inset(details, 12);
        right.CustomMinimumSize = new Vector2(400, 0);
        tab.AddChild(right);
        return tab;
    }

    private void FillShips(HangarState state)
    {
        UiKit.Clear(_shipGrid);
        if (_selectedShip is not { } selected || !state.Owns(selected)) _selectedShip = selected = state.ActiveShip;
        var order = ShipCatalog.PlayerShips.ToList();
        foreach (var owned in state.Ships.OrderBy(owned => order.IndexOf(owned.Type)))
        {
            var (id, type) = (owned.Id, owned.Type);
            var name = state.ShipName(id);
            var active = state.ActiveShip == id;
            var card = new Button
            {
                Text = active ? $"{name}\n✔ Etkin" : name,
                Icon = UiStyle.Icon("Ship"),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Top,
                ToggleMode = true,
                ThemeTypeVariation = UiStyle.RowButton,
                ButtonPressed = id == selected,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(132, 122),
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            card.AddThemeConstantOverride("icon_max_width", 60);
            card.AddThemeColorOverride("icon_normal_color", ShipTint(type));
            card.AddThemeColorOverride("icon_hover_color", ShipTint(type).Lightened(0.2f));
            card.AddThemeColorOverride("icon_pressed_color", ShipTint(type).Lightened(0.2f));
            card.AddThemeColorOverride("icon_hover_pressed_color", ShipTint(type).Lightened(0.2f));
            if (active) card.AddThemeColorOverride("font_color", UiStyle.Accent);
            if (UiKit.LockText(state.Skills, Requirements.For(type)) is { } locked)
            {
                card.TooltipText = locked;
                card.Modulate = new Color(1, 1, 1, 0.55f);
                var padlock = UiKit.Lock(18);
                padlock.Position = new Vector2(6, 6);
                card.AddChild(padlock);
            }
            card.Pressed += () =>
            {
                _selectedShip = id;
                Refresh();
            };
            _shipGrid.AddChild(card);
        }

        var model = state.TypeOf(selected);
        var shown = ShipCatalog.Get(model);
        // Each ship has its own drone layout: the values are those it would fly with.
        var equipped = state.ItemsOn(selected).ToList();
        var stats = LoadoutMath.Compute(state, selected);
        _shipName.Text = state.ShipName(selected);
        UiKit.Clear(_shipStats);
        UiKit.AddStat(_shipStats, "Gövde", stats.MaxHull.ToString("N0"));
        UiKit.AddStat(_shipStats, "Kalkan", stats.MaxShield.ToString("N0"));
        UiKit.AddStat(_shipStats, "Hız", $"{stats.Speed:F1} m/s");
        UiKit.AddStat(_shipStats, "Lazer hasarı", $"{stats.LaserDamageMin}-{stats.LaserDamageMax}");
        UiKit.AddStat(_shipStats, "Menzil", $"{stats.LaserRange:F0} m");
        UiKit.AddStat(_shipStats, "Silah slotu", $"{equipped.Count} / {shown.WeaponSlots}");
        var fitting = Fitting.Of(state, selected);
        UiKit.AddStat(_shipStats, "Güç", $"{fitting.PowerUsed:N0} / {fitting.Power:N0}");
        UiKit.AddStat(_shipStats, "CPU", $"{fitting.CpuUsed:N0} / {fitting.Cpu:N0}");
        if (equipped.Count(item => state.CanUse(item.Type) && !fitting.IsOnline(item)) is > 0 and var offline)
            UiKit.AddStat(_shipStats, "Kapalı silah", $"{offline} (güç ya da CPU yetmiyor)");
        UiKit.AddStat(_shipStats, "Depo", $"{shown.Cargo:N0} birim");
        UiKit.AddStat(_shipStats, "Dron", state.DronesOf(selected).Count() is > 0 and var drones
            ? $"{drones} ekli, {state.FlyingDronesOf(selected).Count()} uçuyor" : "Yok");
        UiKit.AddStat(_shipStats, "Pet", state.HasPet(selected) ? "Ekli" : "Yok");

        var value = Insurance.ValueOf(HangarRules.PaidLossOf(state, selected));
        UiKit.AddStat(_shipStats, "Kaybedilirse", MoneyText(value));
        UiKit.AddStat(_shipStats, "Sigorta öder", MoneyText(Insurance.For(value)));

        FillShipBonuses(state, model);
        FillLosses(state);

        var isActive = state.ActiveShip == selected;
        _useShip.Text = isActive ? "✔ Etkin" : "Aktif Et";
        var shipLock = UiKit.LockText(state.Skills, Requirements.For(model));
        _useShip.Disabled = isActive || !_shownDocked || shipLock is not null;
        _useShip.TooltipText = isActive ? "Şu an bu gemiyle uçuyorsun."
            : shipLock ?? (_shownDocked ? "" : "Gemi yalnızca üs istasyonunda değiştirilir.");
    }

    private static string MoneyText(Payment amount) => amount.Eter == 0
        ? UiKit.Money(amount.Credits, Currency.Credits)
        : $"{UiKit.Money(amount.Credits, Currency.Credits)} + {UiKit.Money(amount.Eter, Currency.Eter)}";

    /// <summary>The last ships lost, newest first, each with what was on it, its price and the button to buy it all again.</summary>
    private void FillLosses(HangarState state)
    {
        UiKit.Clear(_lossRows);
        _shownCredits = (state.Credits, state.Eter);
        _lossPanel.Visible = state.Losses.Count > 0;
        if (state.Losses.Count == 0) return;
        _lossRows.AddChild(UiKit.Label("Kaybedilenler", 15, UiStyle.Heading));
        foreach (var loss in Enumerable.Reverse(state.Losses))
        {
            var price = HangarRules.RebuyPrice(state, loss);
            var parts = new List<string>();
            if (loss.Items.Count > 0) parts.Add($"{loss.Items.Count} silah");
            if (loss.Drones.Count > 0) parts.Add($"{loss.Drones.Count} dron");
            if (loss.Pet is not null) parts.Add("pet");
            var row = UiKit.Row(8);
            var text = UiKit.Column(0);
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            text.AddChild(UiKit.Label($"{ShipCatalog.Get(loss.Type).Name}{(parts.Count > 0 ? $" · {string.Join(", ", parts)}" : "")}", 14));
            text.AddChild(UiKit.Label(MoneyText(price), 12, UiStyle.TextDim));
            text.TooltipText = LossText(loss);
            text.MouseFilter = MouseFilterEnum.Stop;
            row.AddChild(text);
            var poor = state.Credits < price.Credits || state.Eter < price.Eter;
            var buy = UiKit.Button("Yeniden Al", () =>
            {
                _message.Text = "";
                _selectedShip = loss.Ship;
                _hangar.Rebuy(loss);
            }, 34);
            buy.Disabled = poor || !_shownDocked;
            buy.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda alınır."
                : poor ? $"Eksik: {MoneyText(new Payment(Math.Max(0, price.Credits - state.Credits), Math.Max(0, price.Eter - state.Eter)))}"
                : "Hepsini satın alır, eski yerlerine takar ve bu gemiyi etkin eder.";
            row.AddChild(buy);
            _lossRows.AddChild(row);
        }
    }

    /// <summary>Everything that was on a lost ship, a line for each kind.</summary>
    private static string LossText(ShipLoss loss) => string.Join("\n",
        new[] { ShipCatalog.Get(loss.Type).Name }
            .Concat(loss.Items.GroupBy(item => item.Type).Select(group => $"{group.Count()} × {ItemCatalog.Get(group.Key).Name}"))
            .Concat(loss.Drones.GroupBy(drone => drone.Type).Select(group => $"{group.Count()} × {DroneCatalog.Get(group.Key).Name} dronu"))
            .Concat(loss.Pet is { } pet ? pet.Modules.Select(PetCatalog.ModuleName).Prepend(PetCatalog.Name) : []));

    /// <summary>
    /// Under the values: what is special about the ship itself, what its own skill gives (per level and now), and what
    /// the pilot's other skills add to it; the values above count them already.
    /// </summary>
    private void FillShipBonuses(HangarState state, ShipType type)
    {
        UiKit.Clear(_shipBonuses);
        void Title(string text) => _shipBonuses.AddChild(UiKit.Label(text, 13, UiStyle.Heading));
        void Line(string text, Color? color = null) => _shipBonuses.AddChild(UiKit.Label(text, 12, color, wrap: true));

        var ship = ShipCatalog.Get(type);
        Title("Avantajları");
        if (ship.MiningBonus > 0)
        {
            Line($"Maden araçları +%{ship.MiningBonus * 100:0} verimle çalışır", UiStyle.Good);
            Line("Deposu bütün savaş gemilerininkinden büyük", UiStyle.Good);
        }
        var own = SkillCatalog.Of(type);
        var level = state.Skills.Level(own);
        Line($"{ship.Name} yeteneğinin her seviyesi: {SkillBonuses.Text(own)}");
        Line(level > 0 ? $"Seviye {level}: {SkillBonuses.Text(own, level)}" : "Seviye 0: bu gemiyle uçtukça yükselir",
            level > 0 ? UiStyle.Good : UiStyle.TextDim);

        Title("Yeteneklerinden gelenler");
        var any = false;
        foreach (var skill in SkillCatalog.All)
        {
            var stats = SkillCatalog.Get(skill);
            if (stats.Kind == SkillKind.Ship || stats.Group == SkillGroup.Industry || state.Skills.Level(skill) is not (> 0 and var reached)) continue;
            if (SkillBonuses.Text(skill, reached) is not { Length: > 0 } text) continue;
            Line($"{stats.Name} {reached}: {text}", UiStyle.Good);
            any = true;
        }
        if (!any) Line("Henüz yok: yetenekler kullandıkça yükselir.", UiStyle.TextDim);
    }

    /// <summary>Opens the selected ship's equipment page (it need not be the one flown).</summary>
    private void OnEditShipPressed()
    {
        if (_selectedShip is not { } ship) return;
        _message.Text = "";
        _editShip = ship;
        _followTab = null;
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
        _hangar.Send(HangarActionType.ActivateShip, ship.Value);
    }

    private static Color ShipTint(ShipType type) => type switch
    {
        ShipType.Lancer => new Color(0.55f, 1f, 0.65f),
        ShipType.Bastion => new Color(1f, 0.78f, 0.4f),
        ShipType.Falcon => new Color(0.45f, 1f, 1f),
        ShipType.Titan => new Color(1f, 0.6f, 0.35f),
        ShipType.Admiral => new Color(1f, 0.9f, 0.5f),
        ShipType.Mole or ShipType.Mule or ShipType.Mammoth => new Color(0.9f, 0.75f, 0.4f),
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
        var back = UiKit.Button("◂ Gemiler", OnBackPressed);
        back.TooltipText = "Gemilere dön";
        top.AddChild(back);
        _equipmentTitle = UiKit.Label("Ekipman", 16, UiStyle.Heading);
        _equipmentTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _equipmentTitle.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_equipmentTitle);
        left.AddChild(top);
        var actions = UiKit.Row(6);
        _clearButton = UiKit.Button("Tümünü Çıkar", OnUnequipAllPressed);
        _saveButton = UiKit.Button("Kaydet", OnSaveLayoutPressed);
        _saveButton.TooltipText = "Her eşyanın nerede takılı olduğunu (bütün gemiler, dronları ve petleri) kaydeder.";
        _restoreButton = UiKit.Button("Geri Yükle", OnRestoreLayoutPressed);
        actions.AddChild(_clearButton);
        actions.AddChild(_saveButton);
        actions.AddChild(_restoreButton);
        left.AddChild(actions);
        _equipmentTabs = new TabBar { FocusMode = FocusModeEnum.None, ClipTabs = false };
        _equipmentTabs.AddTab("Gemi");
        _equipmentTabs.AddTab("Dronlar");
        _equipmentTabs.AddTab("Pet");
        _equipmentTabs.TabChanged += _ =>
        {
            if (_placingTabs) return;
            _followTab = null;
            Refresh();
        };
        left.AddChild(_equipmentTabs);
        left.AddChild(_fittingPanel = BuildFittingBars());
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
        _itemName = UiKit.Label("", 15, UiStyle.Heading);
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

    /// <summary>The ship's power and CPU: what its online items use of what it has.</summary>
    private Control BuildFittingBars()
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 4);
        (_powerBar, _powerText) = UiKit.TextBar(UiStyle.Amber with { A = 0.8f });
        (_cpuBar, _cpuText) = UiKit.TextBar(UiStyle.Accent with { A = 0.8f });
        foreach (var (name, bar) in new[] { ("Güç", _powerBar), ("CPU", _cpuBar) })
        {
            var label = UiKit.Label(name, 13, UiStyle.TextDim);
            label.VerticalAlignment = VerticalAlignment.Center;
            grid.AddChild(label);
            bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            bar.TooltipText = "Çalışan silahların kullandığı / geminin verdiği. Silahlar takılma sırasıyla açılır; güç ya da CPU " +
                              "yetmeyince kalanlar kapalı durur. Dronlar ve pet kendi gücüyle çalışır.";
            grid.AddChild(bar);
        }
        return grid;
    }

    /// <summary>Fills the power and CPU bars; while an item is offline they also say what all fitted items would need.</summary>
    private void ShowFitting(FittingState fitting)
    {
        UiKit.SetBar(_powerBar, fitting.PowerUsed, fitting.Power);
        UiKit.SetBar(_cpuBar, fitting.CpuUsed, fitting.Cpu);
        _powerText.Text = Text(fitting.PowerUsed, fitting.Power, fitting.PowerFitted);
        _cpuText.Text = Text(fitting.CpuUsed, fitting.Cpu, fitting.CpuFitted);

        static string Text(int used, int has, int needed) =>
            needed > used ? $"{used:N0} / {has:N0}   (hepsi için {needed:N0})" : $"{used:N0} / {has:N0}";
    }

    private void FillEquipment(HangarState state)
    {
        if (_editShip is { } wanted && !state.Owns(wanted)) _editShip = null;
        var edited = _shownShip = _editShip ?? state.ActiveShip;
        var ship = ShipCatalog.Get(state.TypeOf(edited));
        var shipName = state.ShipName(edited);
        _equipmentTitle.Text = edited == state.ActiveShip ? $"Ekipman: {shipName}" : $"Ekipman: {shipName} (etkin değil)";

        // In the order they were fitted: the first come online first.
        var onShip = Fitting.Fitted(state, edited);
        var fitting = Fitting.Of(state, edited);
        _picked.RemoveAll(key => key > 0 ? state.FindItem(key) is null
            : state.Pet is not { } owner || !owner.Modules.Contains((PetModule)(-key)));

        var anyFitted = state.Items.Any(i => i.IsTakenIn(edited)) || (state.HasPet(edited) && state.Pet is { Fitted.Count: > 0 });
        PlaceTabs(state, shipName);
        _clearButton.Disabled = !_shownDocked || !anyFitted;
        _clearButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : $"{shipName} üstündeki her şeyi çıkarır: gemi, dronlar, pet ve petin modülleri (öbür gemiler kalır).";
        _restoreButton.Disabled = !_shownDocked || state.SavedLayout is null;
        _restoreButton.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda."
            : state.SavedLayout is null ? "Henüz kayıt yok; önce Kaydet'e bas."
            : "Eşyaları kaydedilen yerlerine geri takar (bütün gemiler, dronları ve petleri).";

        UiKit.Clear(_sections);
        _fittingPanel.Visible = _equipmentTabs.CurrentTab == ShipEquipmentTab;
        ShowFitting(fitting);
        if (ShowsPet)
            AddPetSections(state);
        else if (_equipmentTabs.CurrentTab == ShipEquipmentTab)
        {
            AddSection("Silahlar", CellZone.Weapons, ship.WeaponSlots, onShip, fitting: fitting);
            if (fitting.AnyOffline)
                _sections.AddChild(UiKit.Label("Kırmızı çerçeveli silahlar kapalı: geminin gücü ya da CPU'su onlara yetmiyor. " +
                                               "Açmak için başka bir silahı çıkar.", 12, UiStyle.TextDim, wrap: true));
            AddMissing(state);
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
    /// The drones and pet tabs are there only while the ship shown has drones or the pet; a tab that goes away while
    /// shown gives way to the ship's own.
    /// </summary>
    private void PlaceTabs(HangarState state, string shipName)
    {
        var drones = state.DronesOf(_shownShip).Count();
        var pet = state.HasPet(_shownShip);
        bool Has(int tab) => tab switch
        {
            DroneEquipmentTab => drones > 0,
            PetEquipmentTab => pet,
            _ => true,
        };

        _placingTabs = true;
        _equipmentTabs.SetTabTitle(ShipEquipmentTab, $"Gemi: {shipName}");
        _equipmentTabs.SetTabTitle(DroneEquipmentTab, $"Dronlar ({state.FlyingDronesOf(_shownShip).Count()}/{drones} uçuyor)");
        _equipmentTabs.SetTabTitle(PetEquipmentTab, $"Pet (Seviye {state.PetLevel})");
        var shown = _equipmentTabs.CurrentTab;
        if (_followTab is { } follow && Has(follow)) (shown, _followTab) = (follow, null);
        if (!Has(shown)) shown = ShipEquipmentTab;
        _equipmentTabs.SetTabHidden(DroneEquipmentTab, drones == 0);
        _equipmentTabs.SetTabHidden(PetEquipmentTab, !pet);
        _equipmentTabs.CurrentTab = shown;
        _placingTabs = false;
    }

    /// <summary>
    /// On the ship's tab: what the pilot owns but the ship has none of, to put with it. Its tab then opens and
    /// everything else about it is done there.
    /// </summary>
    private void AddMissing(HangarState state)
    {
        var ship = _shownShip;
        if (state.Drones.Count > 0 && !state.DronesOf(ship).Any())
        {
            var top = UiKit.Row(6);
            var title = UiKit.Label("Bu gemide dron yok", 13, UiStyle.TextDim);
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            title.VerticalAlignment = VerticalAlignment.Center;
            top.AddChild(title);
            top.AddChild(AddAllDronesButton());
            _sections.AddChild(top);
            AddSpareDrones(state, state.Drones, full: false);
        }
        if (state.Pet is null || state.HasPet(ship)) return;
        var row = UiKit.Row(6);
        var label = UiKit.Label("Bu gemide pet yok: petin hangarda bekliyor", 13, UiStyle.TextDim);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(label);
        row.AddChild(ChangeButton("Peti Bu Gemiye Ekle", "", () =>
        {
            _followTab = PetEquipmentTab;
            _hangar.Send(HangarActionType.SetShipPet, 0, 1, 0, ship);
        }));
        _sections.AddChild(row);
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
        ItemCell.DraggedItems(data) is { } keys && CanDrop(inventory ? CellZone.Inventory : CellZone.Weapons, 0, keys);

    private void DropOnSide(bool inventory, Variant data)
    {
        if (ItemCell.DraggedItems(data) is { } keys) Drop(inventory ? CellZone.Inventory : CellZone.Weapons, 0, keys);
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
        if (fit && _hangar.State is { Pet: { } pet } state && pet.Fitted.Count >= PetCatalog.ModuleSlots(state.PetLevel))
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
        ShowsPet ? item.IsOnPet(_shownShip) : OnShipOrDrone(item);

    /// <summary>On the ship shown or one of its drones (not its pet).</summary>
    private bool OnShipOrDrone(OwnedItem item) => item.FitOn(_shownShip) is { Pet: false };

    /// <summary>Whether the ship shown does not use the item (it is in the inventory and can be fitted).</summary>
    private bool IsFree(HangarState state, OwnedItem item) => !item.IsTakenIn(_shownShip);

    /// <summary>The pet's laser slots and its module slots.</summary>
    private void AddPetSections(HangarState state)
    {
        if (state.Pet is not { } pet) return; // the tab is there only with a pet
        var ship = _shownShip;
        _sections.AddChild(ChangeButton("Peti Gemiden Kaldır", "Pet hangarda bekler; bu gemi için taktığın lazerleri envantere döner.",
            () => _hangar.Send(HangarActionType.SetShipPet, 0, 0, 0, ship)));
        var onPet = Strongest(state.ItemsOnPet(_shownShip)).ToList();
        List<OwnedItem> Of(ItemCategory category) => onPet.Where(i => ItemCatalog.Get(i.Type).Category == category).ToList();
        AddSection("Pet: Lazerler", CellZone.Pet, PetCatalog.LaserSlots(state.PetLevel), Of(ItemCategory.Laser), PetLasersFold);

        var slots = PetCatalog.ModuleSlots(state.PetLevel);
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

    /// <summary>A button that changes what goes with the ship: only at a base station, which it says itself.</summary>
    private Button ChangeButton(string text, string tooltip, Action pressed)
    {
        var button = UiKit.Button(text, () =>
        {
            _message.Text = "";
            pressed();
        });
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        button.Disabled = !_shownDocked;
        button.TooltipText = _shownDocked ? tooltip : "Yalnızca üs istasyonunda.";
        return button;
    }

    /// <summary>
    /// A foldable section with its slots (lasers) per drone put with this ship, then the drones left in the hangar, by
    /// kind, to put with it.
    /// </summary>
    private void AddDroneSections(HangarState state)
    {
        var ship = _shownShip;
        var drones = state.DronesOf(ship).ToList();
        var others = state.Drones.Except(drones).ToList();
        var full = drones.Count >= HangarRules.MaxDronesPerShip;

        var top = UiKit.Row(6);
        var title = UiKit.Label($"Bu gemide {drones.Count} / {HangarRules.MaxDronesPerShip} dron", 13, UiStyle.TextDim);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(title);
        if (others.Count > 0 && !full)
            top.AddChild(AddAllDronesButton());
        if (drones.Count > 0)
            top.AddChild(ChangeButton("Hepsini Kaldır", "Bu geminin dronları hangarda bekler; üstlerindeki eşyalar envantere döner.",
                () => _hangar.Send(HangarActionType.SetShipDrone, 0, 0, 0, ship)));
        _sections.AddChild(top);

        var flying = state.FlyingDronesOf(ship).Select(d => d.Id).ToHashSet();
        if (flying.Count >= Requirements.DroneLimit(state.Skills) && flying.Count < drones.Count)
            _sections.AddChild(UiKit.Label($"Dron Kontrolü yeteneğinle en fazla {Requirements.DroneLimit(state.Skills)} dron birlikte uçar; " +
                                           "öbürleri bekler.", 12, UiStyle.TextDim, wrap: true));
        for (var n = 0; n < drones.Count; n++)
        {
            var drone = drones[n];
            var kind = DroneCatalog.Get(drone.Type);
            var items = Strongest(state.ItemsOnDrone(drone.Id, ship)).ToList();
            var id = drone.Id;
            var section = Foldable($"{n + 1}. {kind.Name}   ({items.Count}/{kind.Slots}){(flying.Contains(id) ? "" : $"   · {UiKit.LockText(state.Skills, Requirements.For(drone.Type)) ?? "uçmuyor"}")}", _foldedDrones.Contains(id),
                folded => Remember(_foldedDrones, id, folded));
            var grid = new GridContainer { Columns = _slotColumns };
            grid.AddThemeConstantOverride("h_separation", 4);
            grid.AddThemeConstantOverride("v_separation", 4);
            for (var i = 0; i < Math.Max(kind.Slots, items.Count); i++)
            {
                var cell = MakeCell(CellZone.Drone, i < items.Count ? items[i] : null);
                cell.DroneId = drone.Id;
                if (cell.Item is null) cell.TooltipText = $"{kind.Name}: boş slot (lazer)";
                grid.AddChild(cell);
            }
            var content = UiKit.Column(4);
            content.AddChild(grid);
            var buttons = UiKit.Row(6);
            buttons.AddChild(ChangeButton("Gemiden Kaldır", "Dron hangarda bekler; üstündeki eşyalar envantere döner.",
                () => _hangar.Send(HangarActionType.SetShipDrone, id, 0, 0, ship)));
            buttons.AddChild(SellButton(drone));
            content.AddChild(buttons);
            section.AddChild(content);
            _sections.AddChild(section);
        }

        if (others.Count == 0) return;
        _sections.AddChild(UiKit.Label("Bu gemiye ekli olmayan dronlar", 14, UiStyle.Heading));
        AddSpareDrones(state, others, full);
    }

    private Button AddAllDronesButton()
    {
        var ship = _shownShip;
        return ChangeButton("Hepsini Ekle", "Hangardaki dronları yer kaldıkça bu gemiye ekler (en çok slotlu olanlar önce).", () =>
        {
            _followTab = DroneEquipmentTab;
            _hangar.Send(HangarActionType.SetShipDrone, 0, 1, 0, ship);
        });
    }

    /// <summary>Drones not with the ship shown, a row per kind: put one with it or sell one.</summary>
    private void AddSpareDrones(HangarState state, IEnumerable<OwnedDrone> others, bool full)
    {
        var ship = _shownShip;
        foreach (var kind in others.GroupBy(drone => drone.Type).OrderByDescending(group => DroneCatalog.Get(group.Key).Slots))
        {
            var one = kind.First();
            var row = UiKit.Row(6);
            var stats = DroneCatalog.Get(kind.Key);
            var name = UiKit.Label($"{kind.Count()} × {stats.Name}   ({stats.Slots} slot)", 13);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(name);
            var add = ChangeButton("Ekle", "Bir tanesini bu gemiye ekler.", () =>
            {
                _followTab = DroneEquipmentTab;
                _hangar.Send(HangarActionType.SetShipDrone, one.Id, 1, 0, ship);
            });
            if (UiKit.LockText(state.Skills, Requirements.For(kind.Key)) is { } locked) (add.Disabled, add.TooltipText) = (true, locked);
            else if (full) (add.Disabled, add.TooltipText) = (true, HangarRules.Message(HangarError.TooManyOnShip));
            row.AddChild(add);
            row.AddChild(SellButton(one));
            _sections.AddChild(row);
        }
    }

    private Button SellButton(OwnedDrone drone)
    {
        var price = HangarRules.SellPrice(drone.Type);
        var sell = UiKit.Button($"Sat ({price:N0} kredi)", () => AskToSell(drone, price));
        sell.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        return sell;
    }

    private void AskToSell(OwnedDrone drone, long price)
    {
        var id = drone.Id;
        WithSellingUnlocked(() => Confirm(
            $"{DroneCatalog.Get(drone.Type).Name} dronunu {price:N0} krediye satmak istiyor musun?\n" +
            "Bütün gemilerden kalkar, üstündeki eşyalar envantere döner.", () =>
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
            grid.AddChild(MakeCell(CellZone.Inventory, item));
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

    /// <summary>Strongest first, by what the item adds.</summary>
    public static IEnumerable<OwnedItem> Strongest(IEnumerable<OwnedItem> items) =>
        items.OrderBy(i => ItemCatalog.Get(i.Type).Category).ThenByDescending(Power);

    private static float Power(OwnedItem item)
    {
        var stats = ItemCatalog.Get(item.Type);
        var rocketsPerMinute = stats.ReloadMs > 0 ? 60_000f / stats.ReloadMs : 0f;
        return stats.DamageMin + stats.DamageMax + rocketsPerMinute + stats.Yield;
    }

    public static string CategoryName(ItemCategory category) => category switch
    {
        ItemCategory.Laser => "Lazerler",
        ItemCategory.RocketLauncher => "Roketatarlar",
        ItemCategory.MiningLaser => "Maden Lazerleri",
        ItemCategory.CrystalCutter => "Kristal Kesiciler",
        _ => category.ToString(),
    };

    /// <param name="fitting">On the ship itself: marks the items its power and CPU do not feed.</param>
    private void AddSection(string title, CellZone zone, int slots, List<OwnedItem> items, int? foldKey = null, FittingState? fitting = null)
    {
        var section = foldKey is { } key
            ? Foldable($"{title}   ({items.Count}/{slots})", _foldedDrones.Contains(key), folded => Remember(_foldedDrones, key, folded))
            : Foldable($"{title}   ({items.Count}/{slots})", _folded.Contains(zone), folded => Remember(_folded, zone, folded));
        var grid = new GridContainer { Columns = _slotColumns };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        for (var i = 0; i < Math.Max(slots, items.Count); i++)
        {
            var cell = MakeCell(zone, i < items.Count ? items[i] : null);
            cell.Offline = cell is { Item: { } item, LockText: null } && fitting?.IsOnline(item) == false;
            grid.AddChild(cell);
        }
        section.AddChild(grid);
        _sections.AddChild(section);
    }

    private ItemCell MakeCell(CellZone zone, OwnedItem? item, PetModule? module = null)
    {
        var cell = module is { } m ? ItemCell.CreateModule(zone, m) : ItemCell.Create(zone, item);
        cell.DragEnabled = _shownDocked;
        if (_hangar.State is { } state && (item is not null || module is not null))
        {
            if (item is not null) cell.Mastery = Mastery.Level(state.Skills, item.Type);
            cell.LockText = UiKit.LockText(state.Skills, item is not null ? Requirements.For(item.Type) : Requirements.For(module!.Value));
        }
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
            foreach (var like in SideCells(cell).Where(c => c.Item is { } other && other.Type == item.Type))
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
            else if (!ShowsDrones && _hangar.State?.HasPet(_shownShip) == true) FitModules([module], true); // drones take no modules: it stays where it is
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
            _hangar.SendBulk(ShowsPet ? HangarActionType.UnequipPet : HangarActionType.Unequip, Takes(state, zone, keys), 0, _shownShip);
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
        if (ShowsDrones || !state.HasPet(_shownShip)) return []; // drones take no modules
        var room = PetCatalog.ModuleSlots(state.PetLevel) - pet.Fitted.Count;
        return modules.Where(m => !pet.Fitted.Contains(m) && Requirements.Meets(state.Skills, Requirements.For(m))).Take(Math.Max(room, 0)).ToList();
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
        free = free.Where(item => state.CanUse(item.Type)).ToList(); // what the skills do not allow stays too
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
                _hangar.SendBulk(action, ids, action == HangarActionType.EquipDrone ? droneId : 0, _shownShip);
    }

    /// <summary>The lasers that fit into the pet's free slots.</summary>
    private List<int> FitsOnPet(HangarState state, IEnumerable<OwnedItem> items)
    {
        if (!state.HasPet(_shownShip)) return [];
        var room = new Dictionary<ItemCategory, int>();
        var fits = new List<int>();
        foreach (var item in items)
        {
            var category = ItemCatalog.Get(item.Type).Category;
            if (!PetCatalog.Carries(category)) continue;
            if (!room.TryGetValue(category, out var free))
                free = PetCatalog.SlotsFor(category, state.PetLevel)
                       - state.ItemsOnPet(_shownShip).Count(i => ItemCatalog.Get(i.Type).Category == category);
            if (free <= 0) continue;
            room[category] = free - 1;
            fits.Add(item.Id);
        }
        return fits;
    }

    /// <summary>The items drones carry, as many as the drones have free slots in all.</summary>
    private List<int> FitsOnDrones(HangarState state, IEnumerable<OwnedItem> items)
    {
        var room = state.DronesOf(_shownShip).Sum(d => DroneCatalog.Get(d.Type).Slots - state.ItemsOnDrone(d.Id, _shownShip).Count());
        return items.Where(i => DroneCatalog.Carries(ItemCatalog.Get(i.Type).Category))
            .Take(Math.Max(room, 0)).Select(i => i.Id).ToList();
    }

    /// <summary>The items that fit into the shown ship's free weapon slots.</summary>
    private List<int> FitsOnShip(HangarState state, IEnumerable<OwnedItem> items)
    {
        var room = ShipCatalog.Get(state.TypeOf(_shownShip)).WeaponSlots - state.ItemsOn(_shownShip).Count();
        return items.Take(Math.Max(room, 0)).Select(i => i.Id).ToList();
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
            var mastery = Mastery.Level(state.Skills, item.Type);
            _itemName.Text = stats.Name;
            var effect = $"{ItemEffect(stats, mastery)} · güç {stats.Power}, CPU {stats.Cpu}";
            _itemInfo.Text = UiKit.LockText(state.Skills, Requirements.For(item.Type)) is { } locked ? $"{effect}\n{locked}"
                : item.IsIn(_shownShip) && !Fitting.Of(state, _shownShip).IsOnline(item) ? $"{effect}\nKapalı: geminin gücü ya da CPU'su yetmiyor"
                : $"{effect}\n{UiKit.MasteryText(state.Skills, item.Type)}";
        }
        else if (count == 1)
        {
            _itemName.Text = PetCatalog.ModuleName(modules[0]);
            _itemInfo.Text = PetCatalog.ModuleText(modules[0]);
        }
        else
        {
            _itemName.Text = $"{count} eşya seçili";
            _itemInfo.Text = picked.Count == 0 ? ""
                : $"Toplam güç {picked.Sum(i => ItemCatalog.Get(i.Type).Power)}, CPU {picked.Sum(i => ItemCatalog.Get(i.Type).Cpu)}";
        }

        var used = picked.Count(i => InUse(state, i)) + modules.Count(m => pet!.Fitted.Contains(m));
        var free = picked.Count(i => IsFree(state, i) && TabTakes(i) && state.CanUse(i.Type))
                   + (ShowsDrones || !state.HasPet(_shownShip) ? 0 : modules.Count(m => !pet!.Fitted.Contains(m) && Requirements.Meets(state.Skills, Requirements.For(m))));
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
            _hangar.SendBulk(ShowsPet ? HangarActionType.UnequipPet : HangarActionType.Unequip, used, 0, _shownShip);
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
        _hangar.Send(HangarActionType.UnequipAll, 0, 0, 0, _shownShip);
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
        if (IsFree(state, item) && UiKit.LockText(state.Skills, Requirements.For(item.Type)) is { } locked)
        {
            _message.Text = $"{locked}.";
            return;
        }
        if (ShowsPet)
        {
            if (item.IsOnPet(_shownShip))
            {
                _hangar.Send(HangarActionType.UnequipPet, item.Id, 0, 0, _shownShip);
                return;
            }
            // What the pet does not carry stays where it is.
            if (IsFree(state, item) && FitsOnPet(state, [item]).Count > 0)
                _hangar.Send(HangarActionType.EquipPet, item.Id, 0, 0, _shownShip);
            return;
        }
        if (OnShipOrDrone(item))
            _hangar.Send(HangarActionType.Unequip, item.Id, 0, 0, _shownShip);
        else if (!IsFree(state, item))
            return; // on the pet: it comes off there
        else if (ShowsDrones)
        {
            // Only to a drone; what drones do not carry stays where it is.
            if (FreeDroneFor(state, stats) is { } carrier)
                _hangar.Send(HangarActionType.EquipDrone, item.Id, 0, carrier.Id, _shownShip);
        }
        else if (HasFreeSlot(state, stats))
            _hangar.Send(HangarActionType.Equip, item.Id, 0, 0, _shownShip);
        else if (FreeDroneFor(state, stats) is { } drone)
            _hangar.Send(HangarActionType.EquipDrone, item.Id, 0, drone.Id, _shownShip);
        // no free slot: nothing happens
    }

    private IEnumerable<ItemCell> AllCells() => Cells(_inventorySections).Concat(Cells(_sections));

    private static IEnumerable<ItemCell> Cells(Node node) =>
        node.GetChildren().SelectMany(child => child is ItemCell cell ? [cell] : Cells(child));

    /// <summary>The drone with a free slot an item of this kind goes to, if drones carry it (those that fly first).</summary>
    private OwnedDrone? FreeDroneFor(HangarState state, ItemStats item) =>
        DroneCatalog.Carries(item.Category) ? state.FindDrone(HangarRules.DroneWithRoom(state, ship: _shownShip)) : null;

    private bool HasFreeSlot(HangarState state, ItemStats item) =>
        HangarRules.UsedSlots(state, _shownShip, item) < HangarRules.SlotsFor(state.TypeOf(_shownShip), item);

    private static string Bonus(int level) =>
        level > 0 ? $"; roket hasarı +%{(Mastery.FactorAt(level) - 1f) * 100:0}" : "";

    /// <summary>What an item adds, at the mastery <paramref name="level"/> of its model.</summary>
    public static string ItemEffect(ItemStats item, int level)
    {
        var factor = Mastery.FactorAt(level);
        return item.Category switch
        {
            ItemCategory.Laser => $"{Math.Round(item.DamageMin * factor)}-{Math.Round(item.DamageMax * factor)} hasar",
            ItemCategory.RocketLauncher => $"{item.ReloadMs / 1000f:0.#} sn'de dolar, bir güdümlü roket{Bonus(level)}",
            ItemCategory.MiningLaser or ItemCategory.CrystalCutter => $"döngüde {item.Yield * factor:0.#} birim ({(item.Category == ItemCategory.MiningLaser ? "kristalde" : "madende")} yarısı)",
            _ => "",
        };
    }

    // ---- Both ----

    /// <summary>The <see cref="PlayerHangar.Version"/> the window was built for.</summary>
    private int _shownVersion;

    /// <summary>
    /// Built again only when what the pilot owns or may use changed: building takes many milliseconds, and in a fight the
    /// hangar changes with every shot and reward (the game stuttered with the window open). Then only what follows the
    /// credits and the experience is updated.
    /// </summary>
    private void OnHangarChanged()
    {
        if (!Visible) return;
        if (_hangar.State is not { } state || _hangar.Version != _shownVersion) Refresh();
        else if (_page == EquipmentTab) FillItemDetail(state);
        else if (state.Losses.Count > 0 && _shownCredits != (state.Credits, state.Eter)) FillLosses(state);
    }

    private (long Credits, long Eter) _shownCredits;

    private void Refresh()
    {
        if (!Visible) return;
        _shownDocked = _isDocked();
        if (_hangar?.State is not { } state) return;
        _shownVersion = _hangar.Version;
        if (_page == ShipsTab) FillShips(state);
        else FillEquipment(state);
    }
}
