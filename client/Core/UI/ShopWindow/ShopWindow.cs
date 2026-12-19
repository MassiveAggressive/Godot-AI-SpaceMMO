using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The shop (B). A menu bar on top: Gemiler, Dronlar, Silahlar (Lazer, Roketatar, Çoklu Roketatar), Jeneratörler
/// (Kalkan, Hız), Cephane (Lazer, Roket) and Pet (Pet, Modüller); a menu with several lists opens a drop-down to choose one. The chosen
/// list's goods stand side by side along the bottom (icon, name, price); the one clicked fills the panel between
/// the menu bar and the list with its values, a quantity box and the buy button. Buying works anywhere (fitting is
/// the hangar's job, at the station). The shared <see cref="HangarRules"/> limits decide what the button allows;
/// the server checks again and the window shows its refusals. Debug builds have a test-credits button.
/// </summary>
[GlobalClass]
public partial class ShopWindow : HudWindow
{
    /// <summary>Menus in bar order (also what <see cref="OpenTab"/> takes).</summary>
    public const int ShipsTab = 0;
    public const int DronesTab = 1;
    public const int WeaponsTab = 2;
    public const int GeneratorsTab = 3;
    public const int AmmoTab = 4;
    public const int PetTab = 5;

    /// <summary>What the test buttons give (development servers only).</summary>
    private const int DevGrantCredits = 1_000_000;
    private const int DevGrantEter = 1_000_000;
    private const float CardWidth = 118;
    private const float CardHeight = 118;

    private static readonly (string Title, string Icon, ShopSection[] Sections)[] Menus =
    [
        ("Gemiler", "Ship", [ShopSection.Ships]),
        ("Dronlar", "Drone", [ShopSection.Drones, ShopSection.Formations]),
        ("Silahlar", "Weapon", [ShopSection.Lasers, ShopSection.RocketLaunchers, ShopSection.MultiLaunchers, ShopSection.MineLayers]),
        ("Jeneratörler", "Generator", [ShopSection.Shields, ShopSection.SpeedGenerators]),
        ("Cephane", "Ammo", [ShopSection.LaserAmmo, ShopSection.Rockets, ShopSection.SalvoRockets, ShopSection.Mines]),
        ("Pet", "Pet", [ShopSection.Pet, ShopSection.PetModules]),
        ("Ekstralar", "Teleport", [ShopSection.Extras]),
    ];

    private PlayerHangar _hangar = null!;
    private Label _stationNote = null!;
    private Label _credits = null!;
    private Label _message = null!;
    private Label _place = null!;
    private readonly List<Button> _menuButtons = new();
    private PopupMenu _dropDown = null!;
    private int _dropDownMenu = -1;
    private HBoxContainer _cards = null!;
    private ScrollContainer _cardScroll = null!;

    private TextureRect _infoIcon = null!;
    private Label _infoName = null!;
    private Label _infoKind = null!;
    private GridContainer _infoStats = null!;
    /// <summary>Long values, wrapped under the grid: in the grid they would make the window wider.</summary>
    private VBoxContainer _infoNotes = null!;
    private const int LongValue = 22;
    private Control _buyColumn = null!;
    private Label _quantityLabel = null!;
    private AmountPicker _quantity = null!;
    private Button _quickBuyButton = null!;
    private Button _quickRemoveButton = null!;

    /// <summary>
    /// The player added buying this many rounds of an ammunition to the quick bar ("Hızlı erişime ekle").
    /// </summary>
    public event Action<AmmoType, int>? QuickBuyAdded;

    /// <summary>The player took buying this many rounds off the quick bar ("Hızlı erişimden çıkar").</summary>
    public event Action<AmmoType, int>? QuickBuyRemoved;

    /// <summary>Whether buying this many rounds is on the quick bar (set by the HUD).</summary>
    public Func<AmmoType, int, bool> HasQuickBuy { get; set; } = (_, _) => false;
    private Label _total = null!;
    private Button _buyButton = null!;

    private ShopSection _section = ShopSection.Ships;
    private ShopEntry? _selected;
    private bool _settingQuantity;
    private ShopEntry? _quantityFor; // the entry the quantity box was set for

    public override void _Ready()
    {
        base._Ready();
        var main = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(main);

        var header = UiKit.Row();
        _stationNote = UiKit.Label("", 14, UiStyle.TextDim);
        _stationNote.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _stationNote.ClipText = true;
        _credits = UiKit.Label("", 17, UiStyle.Amber);
        header.AddChild(_stationNote);
        if (OS.IsDebugBuild())
        {
            header.AddChild(UiKit.Button($"Test: +{DevGrantCredits:N0} kredi",
                () => _hangar.Send(HangarActionType.DevGrantCredits, DevGrantCredits)));
            header.AddChild(UiKit.Button($"Test: +{DevGrantEter:N0} Eter",
                () => _hangar.Send(HangarActionType.DevGrantEter, DevGrantEter)));
        }
        header.AddChild(_credits);
        main.AddChild(header);

        main.AddChild(MenuBar());

        // The item's values fill everything between the menu bar and the list of goods.
        main.AddChild(InfoPanel());

        _cards = UiKit.Row(8);
        _cardScroll = new ScrollContainer
        {
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            CustomMinimumSize = new Vector2(0, CardHeight + 14),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _cardScroll.AddChild(_cards);
        main.AddChild(UiKit.Inset(_cardScroll, 6));

        _message = UiKit.Label("", 14, UiStyle.Bad);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.CustomMinimumSize = new Vector2(0, 20);
        main.AddChild(_message);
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

    /// <summary>Opens the shop on a menu (<see cref="ShipsTab"/>..<see cref="AmmoTab"/>), at its first list.</summary>
    public void OpenTab(int tab)
    {
        if (tab >= 0 && tab < Menus.Length) Show(Menus[tab].Sections[0]);
        Open();
    }

    protected override void OnOpened()
    {
        _message.Text = "";
        Refresh();
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    // ---- Building ----

    private Control MenuBar()
    {
        var bar = UiKit.Row(6);
        for (var i = 0; i < Menus.Length; i++)
        {
            var index = i;
            var (title, icon, sections) = Menus[i];
            var button = UiKit.Button(sections.Length > 1 ? $"{title}  ▾" : title, () => OnMenuPressed(index));
            button.Icon = UiStyle.Icon(icon);
            button.ExpandIcon = false;
            button.AddThemeConstantOverride("icon_max_width", 18);
            button.ToggleMode = true;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _menuButtons.Add(button);
            bar.AddChild(button);
        }
        _dropDown = new PopupMenu();
        _dropDown.IdPressed += OnDropDownChosen;
        _dropDown.PopupHide += () => MarkMenu();
        AddChild(_dropDown);

        var column = UiKit.Column(4);
        column.AddChild(bar);
        _place = UiKit.Label("", 13, UiStyle.TextDim);
        column.AddChild(_place);
        return column;
    }

    private Control InfoPanel()
    {
        var row = UiKit.Row(16);
        var left = UiKit.Column(8);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var top = UiKit.Row(12);
        _infoIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(72, 72),
        };
        top.AddChild(_infoIcon);
        var titles = UiKit.Column(2);
        titles.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titles.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _infoName = UiKit.Label("", 20, UiStyle.Heading, wrap: true);
        _infoKind = UiKit.Label("", 13, UiStyle.TextDim, wrap: true);
        titles.AddChild(_infoName);
        titles.AddChild(_infoKind);
        top.AddChild(titles);
        left.AddChild(top);
        // Name and value pairs, two to a row, so they fit a small window.
        _infoStats = new GridContainer { Columns = 4 };
        _infoStats.AddThemeConstantOverride("h_separation", 16);
        _infoStats.AddThemeConstantOverride("v_separation", 3);
        left.AddChild(_infoStats);
        _infoNotes = UiKit.Column(3);
        left.AddChild(_infoNotes);
        row.AddChild(UiKit.Scroll(left));

        // Quantity above the buy button, at the bottom right.
        var buy = UiKit.Column(6);
        buy.CustomMinimumSize = new Vector2(190, 0);
        buy.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        _quantityLabel = UiKit.Label("Miktar", 13, UiStyle.TextDim);
        buy.AddChild(_quantityLabel);
        _quantity = new AmountPicker { CustomMinimumSize = new Vector2(0, 34) };
        _quantity.AddThemeFontSizeOverride("font_size", 16);
        _quantity.AmountChanged += _ => OnQuantityChanged();
        _quantity.TextChanged += _ => OnQuantityChanged(); // the total follows what is being typed
        buy.AddChild(_quantity);
        _total = UiKit.Label("", 14, UiStyle.Amber);
        _total.HorizontalAlignment = HorizontalAlignment.Right;
        buy.AddChild(_total);
        _buyButton = UiKit.Button("Satın Al", OnBuyPressed, 40);
        buy.AddChild(_buyButton);
        _quickBuyButton = UiKit.Button("Hızlı erişime ekle", OnQuickBuyPressed, 30);
        _quickBuyButton.TooltipText = "Bu miktarda satın almayı hızlı erişim çubuğuna ekler";
        buy.AddChild(_quickBuyButton);
        _quickRemoveButton = UiKit.Button("Hızlı erişimden çıkar", OnQuickRemovePressed, 30);
        _quickRemoveButton.TooltipText = "Bu miktarda satın almayı hızlı erişim çubuğundan ve paletinden kaldırır";
        buy.AddChild(_quickRemoveButton);
        _buyColumn = buy;
        row.AddChild(buy);

        var panel = UiKit.Inset(row, 12);
        panel.SizeFlagsVertical = SizeFlags.ExpandFill;
        return panel;
    }

    // ---- Menus ----

    private void OnMenuPressed(int menu)
    {
        var sections = Menus[menu].Sections;
        if (sections.Length == 1)
        {
            Show(sections[0]);
            return;
        }
        _dropDown.Clear();
        foreach (var section in sections)
        {
            _dropDown.AddRadioCheckItem(SectionName(section), (int)section);
            _dropDown.SetItemChecked(_dropDown.ItemCount - 1, section == _section);
        }
        _dropDownMenu = menu;
        var button = _menuButtons[menu];
        _dropDown.Position = (Vector2I)(button.GetScreenPosition() + new Vector2(0, button.Size.Y + 2));
        _dropDown.MinSize = new Vector2I((int)button.Size.X, 0);
        _dropDown.Popup();
        MarkMenu(menu);
    }

    private void OnDropDownChosen(long id)
    {
        _dropDownMenu = -1;
        Show((ShopSection)id);
    }

    private void Show(ShopSection section)
    {
        if (section != _section) _selected = null;
        _section = section;
        _message.Text = "";
        MarkMenu();
        Refresh();
    }

    /// <summary>Lights the menu of the list shown (or the one whose drop-down is open).</summary>
    private void MarkMenu(int open = -1)
    {
        if (open < 0) open = _dropDown.Visible ? _dropDownMenu : -1;
        for (var i = 0; i < _menuButtons.Count; i++)
            _menuButtons[i].SetPressedNoSignal(i == open || (open < 0 && Menus[i].Sections.Contains(_section)));
    }

    private static int MenuOf(ShopSection section) => Array.FindIndex(Menus, menu => menu.Sections.Contains(section));

    private static string SectionName(ShopSection section) => section switch
    {
        ShopSection.Ships => "Gemiler",
        ShopSection.Drones => "Dronlar",
        ShopSection.Formations => "Formasyonlar",
        ShopSection.Lasers => "Lazer",
        ShopSection.RocketLaunchers => "Roketatar",
        ShopSection.MultiLaunchers => "Çoklu Roketatar",
        ShopSection.MineLayers => "Mayın Bırakıcı",
        ShopSection.Shields => "Kalkan",
        ShopSection.SpeedGenerators => "Hız",
        ShopSection.LaserAmmo => "Lazer",
        ShopSection.Rockets => "Roket",
        ShopSection.SalvoRockets => "Çoklu Roket",
        ShopSection.Mines => "Mayın",
        ShopSection.Pet => "Pet",
        ShopSection.PetModules => "Modüller",
        ShopSection.Extras => "Ekstralar",
        _ => section.ToString(),
    };

    // ---- Lists ----

    private static IEnumerable<ShopEntry> Entries(ShopSection section)
    {
        IEnumerable<int> types = section switch
        {
            ShopSection.Ships => ShipCatalog.PlayerShips.Select(t => (int)t),
            ShopSection.Drones => DroneCatalog.All.Select(t => (int)t),
            ShopSection.Formations => FormationCatalog.ForSale.Select(t => (int)t),
            ShopSection.Lasers => ItemCatalog.In(ItemCategory.Laser).Select(t => (int)t),
            ShopSection.RocketLaunchers => ItemCatalog.In(ItemCategory.RocketLauncher).Select(t => (int)t),
            ShopSection.MultiLaunchers => ItemCatalog.In(ItemCategory.MultiLauncher).Select(t => (int)t),
            ShopSection.MineLayers => ItemCatalog.In(ItemCategory.MineLayer).Select(t => (int)t),
            ShopSection.Extras => ItemCatalog.In(ItemCategory.Extra).Select(t => (int)t),
            ShopSection.Shields => ItemCatalog.In(ItemCategory.Shield).Select(t => (int)t),
            ShopSection.SpeedGenerators => ItemCatalog.In(ItemCategory.Engine).Select(t => (int)t),
            ShopSection.LaserAmmo => AmmoCatalog.Lasers.Select(t => (int)t),
            ShopSection.Rockets => AmmoCatalog.Rockets.Select(t => (int)t),
            ShopSection.SalvoRockets => AmmoCatalog.Salvos.Select(t => (int)t),
            ShopSection.Mines => AmmoCatalog.Mines.Select(t => (int)t),
            ShopSection.Pet => [0],
            ShopSection.PetModules => PetCatalog.Modules.Select(t => (int)t),
            _ => [],
        };
        return types.Select(type => new ShopEntry(section, type));
    }

    private void Refresh()
    {
        if (!Visible || _cards is null) return;
        var menu = MenuOf(_section);
        _place.Text = Menus[menu].Sections.Length > 1 ? $"{Menus[menu].Title}  ›  {SectionName(_section)}" : Menus[menu].Title;
        if (_hangar?.State is not { } state)
        {
            _stationNote.Text = "Mağaza bilgisi bekleniyor...";
            return;
        }
        _credits.Text = $"{UiKit.Money(state.Credits, Currency.Credits)}   ·   {UiKit.Money(state.Eter, Currency.Eter)}";
        _stationNote.Text = "";

        var entries = Entries(_section).ToList();
        if (_selected is not { } selected || !entries.Contains(selected)) _selected = entries.FirstOrDefault();
        UiKit.Clear(_cards);
        foreach (var entry in entries) _cards.AddChild(Card(state, entry));
        FillInfo(state);
    }

    private Control Card(HangarState state, ShopEntry entry)
    {
        var look = Look(entry);
        var button = new Button
        {
            ToggleMode = true,
            ButtonPressed = entry == _selected,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(CardWidth, CardHeight),
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = look.Name,
        };
        button.Pressed += () =>
        {
            _selected = entry;
            _message.Text = "";
            foreach (var other in _cards.GetChildren().OfType<Button>()) other.SetPressedNoSignal(other == button);
            if (_hangar.State is { } now) FillInfo(now);
        };
        var column = UiKit.Column(2);
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, 6);
        column.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(new TextureRect
        {
            Texture = IconOf(entry, look.Icon),
            Modulate = look.Tint,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(0, 52),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        var name = UiKit.Label(look.Name, 13, UiStyle.Text, wrap: true);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        name.SizeFlagsVertical = SizeFlags.ExpandFill;
        name.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(name);
        var price = UiKit.Label(PriceText(state, entry), 13, UiStyle.Amber);
        price.HorizontalAlignment = HorizontalAlignment.Center;
        price.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(price);
        button.AddChild(column);
        return button;
    }

    private static string PriceText(HangarState state, ShopEntry entry) => entry.Section switch
    {
        ShopSection.Ships when state.Owns((ShipType)entry.Type) => "Hangarında",
        ShopSection.Formations when state.OwnsFormation((FormationType)entry.Type) => "Sende",
        ShopSection.Pet when state.Pet is not null => "Sende",
        ShopSection.PetModules when state.Pet?.Modules.Contains((PetModule)entry.Type) == true => "Sende",
        ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines => $"{UnitPrice(entry):N0} / adet",
        _ => UiKit.Money(UnitPrice(entry), CurrencyOf(entry)),
    };

    /// <summary>What an entry is paid in: Eter for the special items, credits for everything else.</summary>
    private static Currency CurrencyOf(ShopEntry entry) =>
        entry.Section == ShopSection.Formations ? FormationCatalog.Get((FormationType)entry.Type).Currency
        : entry.Section is ShopSection.Ships or ShopSection.Drones or ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines
            or ShopSection.Pet or ShopSection.PetModules
            ? Currency.Credits
            : ItemCatalog.Get((ItemType)entry.Type).Currency;

    private static long UnitPrice(ShopEntry entry) => entry.Section switch
    {
        ShopSection.Ships => ShipCatalog.Get((ShipType)entry.Type).Price,
        ShopSection.Drones => DroneCatalog.Get((DroneType)entry.Type).Price,
        ShopSection.Formations => FormationCatalog.Get((FormationType)entry.Type).Price,
        ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines => AmmoCatalog.Get((AmmoType)entry.Type).PricePerRound,
        ShopSection.Pet => PetCatalog.Price,
        ShopSection.PetModules => PetCatalog.ModulePrice((PetModule)entry.Type),
        _ => ItemCatalog.Get((ItemType)entry.Type).Price,
    };

    /// <summary>A card's picture: the named icon, or a formation's own drawing.</summary>
    private static Texture2D? IconOf(ShopEntry entry, string icon) =>
        entry.Section == ShopSection.Formations ? FormationIcon.Of((FormationType)entry.Type) : UiStyle.Icon(icon);

    private static (string Name, string Icon, Color Tint) Look(ShopEntry entry)
    {
        switch (entry.Section)
        {
            case ShopSection.Formations:
                var formation = FormationCatalog.Get((FormationType)entry.Type);
                return (formation.Name, "Drone", formation.Currency == Currency.Eter ? UiStyle.Amber : UiStyle.Accent);
            case ShopSection.Ships:
                return (ShipCatalog.Get((ShipType)entry.Type).Name, "Ship", UiStyle.Heading);
            case ShopSection.Pet:
                return (PetCatalog.Name, "Pet", new Color(0.45f, 1f, 0.85f));
            case ShopSection.PetModules:
                var module = (PetModule)entry.Type;
                return (PetCatalog.ModuleName(module), "Pet", module switch
                {
                    PetModule.Defense => UiStyle.Accent,
                    PetModule.Collect => UiStyle.Good,
                    _ => UiStyle.Bad,
                });
            case ShopSection.Drones:
                var drone = (DroneType)entry.Type;
                return (DroneCatalog.Get(drone).Name, "Drone", drone == DroneType.Sentinel ? UiStyle.Amber : UiStyle.Accent);
            case ShopSection.LaserAmmo:
            case ShopSection.Rockets:
            case ShopSection.SalvoRockets:
            case ShopSection.Mines:
                var ammo = (AmmoType)entry.Type;
                var stats = AmmoCatalog.Get(ammo);
                var tint = ammo switch
                {
                    AmmoType.Standard => UiStyle.TextDim,
                    AmmoType.Plasma or AmmoType.Rocket3 or AmmoType.Salvo3 => UiStyle.Amber,
                    _ when stats.IsMine => QuickAction.MineColor(ammo),
                    _ => UiStyle.Good,
                };
                return (stats.IsLaser ? $"{stats.Name} (x{stats.DamageMultiplier:0})" : stats.Name,
                    stats.Kind switch { AmmoKind.Rocket => "Rocket", AmmoKind.Salvo => "Salvo", AmmoKind.Mine => "Mine", _ => "Ammo" },
                    tint);
            default:
                var item = (ItemType)entry.Type;
                var icon = ItemCatalog.Get(item).Category switch
                {
                    ItemCategory.Laser => "Laser",
                    ItemCategory.Shield => "Shield",
                    ItemCategory.RocketLauncher => "RocketLauncher",
                    ItemCategory.MultiLauncher => "MultiLauncher",
                    ItemCategory.MineLayer => "MineLayer",
                    ItemCategory.Extra => "Teleport",
                    _ => "Engine",
                };
                return (ItemCatalog.Get(item).Name, icon, UiStyle.TierColor(item));
        }
    }

    // ---- The chosen item ----

    private void FillInfo(HangarState state)
    {
        UiKit.Clear(_infoStats);
        UiKit.Clear(_infoNotes);
        if (_selected is not { } entry)
        {
            _infoIcon.Texture = null;
            _infoName.Text = "";
            _infoKind.Text = "";
            _buyColumn.Visible = false;
            return;
        }
        var look = Look(entry);
        _infoIcon.Texture = IconOf(entry, look.Icon);
        _infoIcon.Modulate = look.Tint;
        _infoName.Text = look.Name;
        var (kind, maxCount, defaultCount) = Describe(state, entry);
        _infoKind.Text = kind;

        // Quantity: how many can still be bought (ships one at a time; free ammunition not at all).
        var unit = UnitPrice(entry);
        _buyColumn.Visible = true;
        var single = entry.Section is ShopSection.Ships or ShopSection.Formations or ShopSection.Pet or ShopSection.PetModules;
        _quantityLabel.Visible = _quantity.Visible = !single && maxCount > 0;
        _settingQuantity = true;
        // A new entry starts at its usual quantity; the same one keeps what was typed (within the new limit).
        var keep = _quantityFor == entry ? _quantity.Value : defaultCount;
        _quantityFor = entry;
        _quantity.Presets = entry.Section is ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines
            ? AmountPicker.AmmoAmounts
            : AmountPicker.ItemAmounts;
        _quantity.Max = Math.Max(maxCount, 1);
        _quantity.Value = Math.Clamp(keep, 1, Math.Max(maxCount, 1));
        _settingQuantity = false;
        UpdateTotal(state, unit, maxCount);
    }

    /// <summary>Fills the values grid; returns the kind line, how many can be bought now and the default quantity.</summary>
    private (string Kind, int MaxCount, int DefaultCount) Describe(HangarState state, ShopEntry entry)
    {
        switch (entry.Section)
        {
            case ShopSection.Ships:
            {
                var type = (ShipType)entry.Type;
                var ship = ShipCatalog.Get(type);
                Stat("Gövde", ship.MaxHull.ToString("N0"));
                Stat("Hız", $"{ship.Speed:F0} m/s");
                Stat("Lazer slotu", ship.LaserSlots.ToString());
                Stat("Roketatar slotu", ship.RocketLauncherSlots.ToString());
                Stat("Çoklu roketatar slotu", ship.MultiLauncherSlots.ToString());
                Stat("Mayın bırakıcı slotu", ship.MineLayerSlots.ToString());
                Stat("Ekstra slotu", ship.ExtraSlots.ToString());
                Stat("Jeneratör slotu", ship.GeneratorSlots.ToString());
                Stat("Fiyat", $"{ship.Price:N0} kredi");
                return ("Gemi", state.Owns(type) ? 0 : 1, 1);
            }
            case ShopSection.Drones:
            {
                var drone = DroneCatalog.Get((DroneType)entry.Type);
                Stat("Slot", $"{drone.Slots} (lazer veya kalkan jeneratörü)");
                Stat("Dronların", $"{state.Drones.Count} / {HangarRules.MaxDrones}");
                Stat("Fiyat", $"{drone.Price:N0} kredi");
                return ("Dron", HangarRules.MaxDrones - state.Drones.Count, 1);
            }
            case ShopSection.Pet:
            {
                Stat("Gövde", $"{PetCatalog.MaxHull(0):N0} (seviyeyle artar)");
                Stat("Slotlar", $"{PetCatalog.LaserSlots(0)} lazer, {PetCatalog.ShieldSlots(0)} kalkan, {PetCatalog.ModuleSlots(0)} modül");
                Stat("Yükseltme", $"{PetCatalog.MaxLevel} seviye; slot açar, gövdeyi artırır");
                Stat("Yakıt", "Gerekmez");
                Stat("Kullanım", "Pet penceresi (L) ve hızlı erişim çubuğu");
                Stat("Fiyat", UiKit.Money(PetCatalog.Price, Currency.Credits));
                return ("Seninle uçan yardımcı gemi", state.Pet is null ? 1 : 0, 1);
            }
            case ShopSection.PetModules:
            {
                var module = (PetModule)entry.Type;
                Stat("Etkisi", PetCatalog.ModuleText(module));
                Stat("Fiyat", UiKit.Money(PetCatalog.ModulePrice(module), Currency.Credits));
                var can = state.Pet is { } pet && !pet.Modules.Contains(module);
                return ("Pet modülü", can ? 1 : 0, 1);
            }
            case ShopSection.Formations:
            {
                var type = (FormationType)entry.Type;
                var formation = FormationCatalog.Get(type);
                Stat("Etkisi", "Yalnızca görünüş: dronların gemi etrafındaki dizilişi");
                Stat("Kullanım", "Hızlı erişim çubuğunun Formasyonlar sekmesinden seçilir");
                Stat("Fiyat", UiKit.Money(formation.Price, formation.Currency));
                return ("Dron formasyonu", state.OwnsFormation(type) ? 0 : 1, 1);
            }
            case ShopSection.LaserAmmo:
            case ShopSection.Rockets:
            case ShopSection.SalvoRockets:
            case ShopSection.Mines:
            {
                var type = (AmmoType)entry.Type;
                var ammo = AmmoCatalog.Get(type);
                switch (ammo.Kind)
                {
                    case AmmoKind.Rocket or AmmoKind.Salvo:
                        Stat("Hasar", $"{ammo.Damage} (roketatarın seviyesiyle artar)");
                        Stat("Menzil", $"{CombatMath.RocketRange:F0} m");
                        Stat("Kullanan", ammo.IsRocket ? "Roketatar" : "Çoklu roketatar");
                        break;
                    case AmmoKind.Mine:
                        if (ammo.SlowPercent > 0)
                            Stat("Etkisi", $"{ammo.Radius:0} m içindeki herkesi {ammo.EffectMs / 1000} sn %{ammo.SlowPercent} yavaşlatır");
                        else Stat("Hasar", $"{ammo.Damage:N0} ({ammo.Radius:0} m içindeki herkese)");
                        Stat("Kullanım", "Mayın bırakıcıyla bırakılır; 5 sn sonra üstünden geçen ilk gemiyle patlar. Kendine ve petine işlemez.");
                        break;
                    default:
                        Stat("Hasar", $"x{ammo.DamageMultiplier:0}");
                        break;
                }
                Stat("Elinde", state.AmmoCount(type).ToString("N0"));
                Stat("Fiyat", $"{ammo.PricePerRound:N0} kredi / adet");
                var room = HangarRules.MaxAmmo - (long)state.AmmoCount(type);
                return (ammo.Kind switch
                    {
                        AmmoKind.Rocket => "Roket",
                        AmmoKind.Salvo => "Çoklu roket",
                        AmmoKind.Mine => "Mayın",
                        _ => "Lazer cephanesi",
                    },
                    (int)Math.Clamp(room, 0, HangarRules.MaxAmmoPerPurchase), 100);
            }
            default:
            {
                var type = (ItemType)entry.Type;
                var item = ItemCatalog.Get(type);
                switch (item.Category)
                {
                    case ItemCategory.Laser:
                        Stat("Hasar", $"{item.DamageMin}-{item.DamageMax}");
                        break;
                    case ItemCategory.Shield:
                        Stat("Kalkan", $"+{item.Shield:N0}");
                        Stat("Emme", $"%{item.Absorb * 100:0}");
                        break;
                    case ItemCategory.Engine:
                        Stat("Hız", $"+{item.Speed:0.#} m/s");
                        break;
                    case ItemCategory.RocketLauncher:
                        Stat("Atış", $"{item.ReloadMs / 1000f:0.#} sn'de bir roket");
                        Stat("Menzil", $"{CombatMath.RocketRange:F0} m");
                        break;
                    case ItemCategory.MultiLauncher:
                        Stat("Salvo", $"{item.Salvo} roket");
                        Stat("Doldurma", $"{item.ReloadMs / 1000f:0.#} sn'de bir roket ({item.Salvo * item.ReloadMs / 1000f:0.#} sn'de dolar)");
                        Stat("Menzil", $"{CombatMath.RocketRange:F0} m");
                        break;
                    case ItemCategory.Extra:
                        Stat("Etkisi", $"Kullanınca {HangarRules.TeleportDelayMs / 1000} sn sonra en yakın üssüne ışınlar (beklerken ölürsen olmaz)");
                        Stat("Bekleme", $"{item.ReloadMs / 1000} sn'de bir kullanılır");
                        Stat("Kullanım", "Gemideki ekstra slotuna takılır; hızlı erişim çubuğunun Ekstralar sekmesinden kullanılır");
                        break;
                    case ItemCategory.MineLayer:
                        Stat("Bırakma", $"{item.ReloadMs / 1000f:0.#} sn'de bir mayın");
                        Stat("Kullanım", "Mayınlar hızlı erişim çubuğunun Mayınlar sekmesinden bırakılır");
                        break;
                }
                Stat("Elinde", state.Items.Count(i => i.Type == type).ToString());
                Stat("Fiyat", UiKit.Money(item.Price, item.Currency));
                var kind = item.Category switch
                {
                    ItemCategory.Laser => "Silah · Lazer",
                    ItemCategory.RocketLauncher => "Silah · Roketatar",
                    ItemCategory.MultiLauncher => "Silah · Çoklu Roketatar",
                    ItemCategory.MineLayer => "Silah · Mayın Bırakıcı",
                    ItemCategory.Extra => "Ekstra · Işınlanma",
                    ItemCategory.Shield => "Jeneratör · Kalkan",
                    _ => "Jeneratör · Hız",
                };
                return (kind, HangarRules.MaxItemsPerPurchase, 1);
            }
        }
    }

    /// <summary>
    /// A name and value of the selected entry. Long values go under the grid as wrapped text, so the window keeps the
    /// size the player gave it whatever is selected.
    /// </summary>
    private void Stat(string name, string value)
    {
        if (value.Length <= LongValue)
        {
            UiKit.AddStat(_infoStats, name, value);
            return;
        }
        var note = UiKit.Label($"{name}: {value}", 14, UiStyle.Text, wrap: true);
        _infoNotes.AddChild(note);
    }

    private void OnQuantityChanged()
    {
        if (_settingQuantity || _hangar.State is not { } state || _selected is not { } entry) return;
        UpdateTotal(state, UnitPrice(entry), _quantity.Max);
    }

    /// <summary>For ammunition: add this purchase to the quick bar, or take it off when it is there.</summary>
    private void UpdateQuickButtons()
    {
        var ammo = _selected is { Section: ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines };
        var listed = ammo && HasQuickBuy((AmmoType)_selected!.Value.Type, Quantity());
        _quickBuyButton.Visible = ammo && !listed;
        _quickRemoveButton.Visible = listed;
    }

    private void UpdateTotal(HangarState state, long unit, int maxCount)
    {
        UpdateQuickButtons();
        var entry = _selected!.Value;
        var count = Quantity();
        var total = unit * count;
        var free = unit == 0;
        var currency = CurrencyOf(entry);
        _total.Text = free ? "" : $"Toplam: {UiKit.Money(total, currency)}";
        string? why = null;
        if (free) why = "Satın almaya gerek yok.";
        else if (maxCount <= 0)
            why = entry.Section switch
            {
                ShopSection.Ships => "Bu gemi zaten sende.",
                ShopSection.Formations => "Bu formasyon zaten sende.",
                ShopSection.Pet => "Pet zaten sende.",
                ShopSection.PetModules when state.Pet is null => "Önce pet almalısın.",
                ShopSection.PetModules => "Bu modül zaten sende.",
                ShopSection.Drones => $"En fazla {HangarRules.MaxDrones} dron.",
                ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines => "Daha fazla taşıyamazsın.",
                _ => "Envanter dolu.",
            };
        else if (state.Balance(currency) < total) why = currency == Currency.Eter ? "Eterin yetmiyor." : "Kredin yetmiyor.";
        _buyButton.Disabled = why is not null;
        _buyButton.TooltipText = why ?? "";
        _buyButton.Text = free ? "Bedava"
            : entry.Section is ShopSection.Ships or ShopSection.Formations or ShopSection.Pet or ShopSection.PetModules ? "Satın Al"
            : $"Satın Al ({count:N0})";
    }

    private int Quantity() => _quantity.Visible ? _quantity.Current() : 1;

    private void OnQuickBuyPressed()
    {
        if (_selected is not { Section: ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines } entry) return;
        var count = Quantity();
        QuickBuyAdded?.Invoke((AmmoType)entry.Type, count);
        UpdateQuickButtons();
    }

    private void OnQuickRemovePressed()
    {
        if (_selected is not { Section: ShopSection.LaserAmmo or ShopSection.Rockets or ShopSection.SalvoRockets or ShopSection.Mines } entry) return;
        QuickBuyRemoved?.Invoke((AmmoType)entry.Type, Quantity());
        UpdateQuickButtons();
    }

    private void OnBuyPressed()
    {
        if (_selected is not { } entry) return;
        _message.Text = "";
        var count = Quantity();
        switch (entry.Section)
        {
            case ShopSection.Ships:
                _hangar.Send(HangarActionType.BuyShip, entry.Type);
                break;
            case ShopSection.Drones:
                _hangar.Send(HangarActionType.BuyDrone, entry.Type, count);
                break;
            case ShopSection.Formations:
                _hangar.Send(HangarActionType.BuyFormation, entry.Type);
                break;
            case ShopSection.Pet:
                _hangar.Send(HangarActionType.BuyPet, 0);
                break;
            case ShopSection.PetModules:
                _hangar.Send(HangarActionType.BuyPetModule, entry.Type);
                break;
            case ShopSection.LaserAmmo:
            case ShopSection.Rockets:
            case ShopSection.SalvoRockets:
            case ShopSection.Mines:
                _hangar.Send(HangarActionType.BuyAmmo, entry.Type, count);
                break;
            default:
                _hangar.Send(HangarActionType.BuyItem, entry.Type, count);
                break;
        }
    }
}
