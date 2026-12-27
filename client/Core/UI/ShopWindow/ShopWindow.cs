using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Combat;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The shop (B). A menu bar on top: Gemiler, Dronlar, Silahlar (Lazer, Roketatar),
/// Cephane (Lazer, Roket) and Pet (Pet, Modüller); a menu with several lists opens a drop-down to choose one. The chosen
/// list's goods stand side by side along the bottom (icon, name, price); the one clicked fills the panel between
/// the menu bar and the list with its values, a quantity box and the buy button. What needs a place to be put is bought
/// only at a station (ships at a base), into its inventory; ammunition and formations anywhere. The shared <see cref="HangarRules"/> limits decide what the button allows;
/// the server checks again and the window shows its refusals. Debug builds have a test-credits button.
/// </summary>
[GlobalClass]
public partial class ShopWindow : HudWindow
{
    /// <summary>Menus in bar order (also what <see cref="OpenTab"/> takes).</summary>
    public const int ShipsTab = 0;
    public const int DronesTab = 1;
    public const int WeaponsTab = 2;
    public const int AmmoTab = 3;
    public const int PetTab = 4;

    /// <summary>What the test buttons give (development servers only).</summary>
    private const int DevGrantCredits = 1_000_000;
    private const int DevGrantEter = 1_000_000;
    private const float CardWidth = 118;
    private const float CardHeight = 130;

    private static readonly (string Title, string Icon, ShopSection[] Sections)[] Menus =
    [
        ("Gemiler", "Ship", [ShopSection.Ships]),
        ("Dronlar", "Drone", [ShopSection.Drones, ShopSection.Formations]),
        ("Silahlar", "Weapon", [ShopSection.Lasers, ShopSection.RocketLaunchers, ShopSection.MiningTools]),
        ("Cephane", "Ammo", [ShopSection.LaserAmmo, ShopSection.Rockets]),
        ("Pet", "Pet", [ShopSection.Pet, ShopSection.PetModules]),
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
    /// <summary>What the chosen thing still asks of the skills.</summary>
    private Label _infoLock = null!;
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
        var bar = UiKit.Row(0);
        for (var i = 0; i < Menus.Length; i++)
        {
            var index = i;
            var (title, icon, sections) = Menus[i];
            var button = UiKit.Button(sections.Length > 1 ? $"{title}  ▾" : title, () => OnMenuPressed(index));
            button.Icon = UiStyle.Icon(icon);
            button.ExpandIcon = false;
            button.AddThemeConstantOverride("icon_max_width", 18);
            button.ToggleMode = true;
            button.ThemeTypeVariation = UiStyle.TabButton;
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
        _infoLock = UiKit.Label("", 14, UiStyle.Bad, wrap: true);
        titles.AddChild(_infoLock);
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
        _buyButton = UiKit.Button("Satın Al", OnBuyPressed, 26);
        buy.AddChild(_buyButton);
        _quickBuyButton = UiKit.Button("Hızlı erişime ekle", OnQuickBuyPressed, 26);
        _quickBuyButton.TooltipText = "Bu miktarda satın almayı hızlı erişim çubuğuna ekler";
        buy.AddChild(_quickBuyButton);
        _quickRemoveButton = UiKit.Button("Hızlı erişimden çıkar", OnQuickRemovePressed, 26);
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
        ShopSection.LaserAmmo => "Lazer",
        ShopSection.Rockets => "Roket",
        ShopSection.Pet => "Pet",
        ShopSection.PetModules => "Modüller",
        ShopSection.MiningTools => "Maden araçları",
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
            ShopSection.MiningTools => ItemCatalog.In(ItemCategory.MiningLaser).Concat(ItemCatalog.In(ItemCategory.CrystalCutter)).Select(t => (int)t),
            ShopSection.LaserAmmo => AmmoCatalog.Lasers.Select(t => (int)t),
            ShopSection.Rockets => AmmoCatalog.Rockets.Select(t => (int)t),
            ShopSection.Pet => [0],
            ShopSection.PetModules => PetCatalog.Modules.Select(t => (int)t),
            _ => [],
        };
        return types.Select(type => new ShopEntry(section, type));
    }

    /// <summary>The <see cref="PlayerHangar.Version"/> the window was built for.</summary>
    private int _shownVersion = -1;

    /// <summary>
    /// The cards are built again only when what the pilot owns or may use changed (it takes milliseconds, and in a fight
    /// the hangar changes with every shot and reward); otherwise only the money and what it buys are updated.
    /// </summary>
    private void OnHangarChanged()
    {
        if (!Visible || _cards is null) return;
        if (_hangar.State is not { } state || _hangar.Version != _shownVersion || _selected is not { } entry)
        {
            Refresh();
            return;
        }
        ShowMoney(state);
        UpdateTotal(state, UnitPrice(entry), Room(state, entry) ?? _maxCount);
    }

    private void ShowMoney(HangarState state) =>
        _credits.Text = $"{UiKit.Money(state.Credits, Currency.Credits)}   ·   {UiKit.Money(state.Eter, Currency.Eter)}";

    /// <summary>How many rounds of an ammunition entry this station still takes at once (null: not ammunition).</summary>
    private static int? Room(HangarState state, ShopEntry entry) =>
        entry.Section is ShopSection.LaserAmmo or ShopSection.Rockets
            ? (int)Math.Clamp(HangarRules.MaxAmmo - (long)(state.StoreAt(Place.AtStation(state.Station))?.Count((AmmoType)entry.Type) ?? 0), 0, HangarRules.MaxAmmoPerPurchase)
            : null;

    /// <summary>How many of the selected entry could be bought when its panel was filled.</summary>
    private int _maxCount;

    private void Refresh()
    {
        if (!Visible || _cards is null) return;
        _shownVersion = _hangar?.Version ?? -1;
        var menu = MenuOf(_section);
        _place.Text = Menus[menu].Sections.Length > 1 ? $"{Menus[menu].Title}  ›  {SectionName(_section)}" : Menus[menu].Title;
        if (_hangar?.State is not { } state)
        {
            _stationNote.Text = "Mağaza bilgisi bekleniyor...";
            return;
        }
        ShowMoney(state);
        _stationNote.Text = state.Station != 0 ? $"Aldıkların {MapCatalog.Get(state.Station).Name} istasyonunun envanterine konur." : "Uzayda yalnızca formasyon alınır.";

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
            ThemeTypeVariation = UiStyle.RowButton,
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
        if (LockOf(state, entry) is { } locked)
        {
            column.Modulate = new Color(1, 1, 1, 0.4f);
            button.TooltipText = $"{look.Name}\n{locked}";
            var padlock = UiKit.Lock(18);
            padlock.Position = new Vector2(6, 6);
            button.AddChild(padlock);
        }
        return button;
    }

    /// <summary>What the pilot's skills lack for an entry (null: nothing).</summary>
    private static string? LockOf(HangarState state, ShopEntry entry) => UiKit.LockText(state.Skills, entry.Section switch
    {
        ShopSection.Ships => Requirements.For((ShipType)entry.Type),
        ShopSection.Drones => Requirements.For((DroneType)entry.Type),
        ShopSection.Formations => Requirements.For((FormationType)entry.Type),
        ShopSection.LaserAmmo or ShopSection.Rockets => Requirements.For((AmmoType)entry.Type),
        ShopSection.Pet => Requirements.Pet,
        ShopSection.PetModules => Requirements.For((PetModule)entry.Type),
        _ => Requirements.For((ItemType)entry.Type),
    });

    private static string PriceText(HangarState state, ShopEntry entry) => entry.Section switch
    {
        ShopSection.Formations when state.OwnsFormation((FormationType)entry.Type) => "Sende",
        ShopSection.LaserAmmo or ShopSection.Rockets => $"{UnitPrice(entry):N0} / adet",
        _ => UiKit.Money(UnitPrice(entry), CurrencyOf(entry)),
    };

    /// <summary>What an entry is paid in: Eter for the special items, credits for everything else.</summary>
    private static Currency CurrencyOf(ShopEntry entry) =>
        entry.Section == ShopSection.Formations ? FormationCatalog.Get((FormationType)entry.Type).Currency
        : entry.Section is ShopSection.Ships or ShopSection.Drones or ShopSection.LaserAmmo or ShopSection.Rockets
            or ShopSection.Pet or ShopSection.PetModules
            ? Currency.Credits
            : ItemCatalog.Get((ItemType)entry.Type).Currency;

    private static long UnitPrice(ShopEntry entry) => entry.Section switch
    {
        ShopSection.Ships => ShipCatalog.Get((ShipType)entry.Type).Price,
        ShopSection.Drones => DroneCatalog.Get((DroneType)entry.Type).Price,
        ShopSection.Formations => FormationCatalog.Get((FormationType)entry.Type).Price,
        ShopSection.LaserAmmo or ShopSection.Rockets => AmmoCatalog.Get((AmmoType)entry.Type).PricePerRound,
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
                return (DroneCatalog.Get(drone).Name, "Drone", drone switch
                {
                    DroneType.Sentinel => UiStyle.Amber,
                    DroneType.Guardian => new Color(0.8f, 0.6f, 1f),
                    _ => UiStyle.Accent,
                });
            case ShopSection.LaserAmmo:
            case ShopSection.Rockets:
                var ammo = (AmmoType)entry.Type;
                var stats = AmmoCatalog.Get(ammo);
                var tint = ammo switch
                {
                    AmmoType.Standard => UiStyle.TextDim,
                    AmmoType.Plasma or AmmoType.Rocket3 => UiStyle.Amber,
                    _ => UiStyle.Good,
                };
                return (stats.IsLaser ? $"{stats.Name} (x{stats.DamageMultiplier:0})" : stats.Name,
                    stats.IsRocket ? "Rocket" : "Ammo",
                    tint);
            default:
                var item = (ItemType)entry.Type;
                var icon = UiStyle.IconName(ItemCatalog.Get(item).Category);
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
            _infoLock.Text = "";
            _buyColumn.Visible = false;
            return;
        }
        var look = Look(entry);
        _infoIcon.Texture = IconOf(entry, look.Icon);
        _infoIcon.Modulate = look.Tint;
        _infoName.Text = look.Name;
        var (kind, maxCount, defaultCount) = Describe(state, entry);
        _maxCount = maxCount;
        _infoKind.Text = kind;
        _infoLock.Text = LockOf(state, entry) ?? "";
        _infoLock.Visible = _infoLock.Text.Length > 0;

        // Quantity: how many can still be bought (ships one at a time; free ammunition not at all).
        var unit = UnitPrice(entry);
        _buyColumn.Visible = true;
        var single = entry.Section is ShopSection.Ships or ShopSection.Formations;
        _quantityLabel.Visible = _quantity.Visible = !single && maxCount > 0;
        _settingQuantity = true;
        // A new entry starts at its usual quantity; the same one keeps what was typed (within the new limit).
        var keep = _quantityFor == entry ? _quantity.Value : defaultCount;
        _quantityFor = entry;
        _quantity.Presets = entry.Section is ShopSection.LaserAmmo or ShopSection.Rockets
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
                Stat("Kalkan", ship.MaxShield.ToString("N0"));
                Stat("Hız", $"{ship.Speed:F0} m/s");
                Stat("Depo", $"{ship.Cargo:N0} birim");
                if (ship.MiningBonus > 0) Stat("Maden verimi", $"+%{ship.MiningBonus * 100:0}");
                Stat("Seviye başına", SkillBonuses.Text(SkillCatalog.Of((ShipType)entry.Type)));
                Stat("Silah slotu", $"{ship.WeaponSlots} (lazer, roketatar ya da maden aracı)");
                Stat("Güç", $"{ship.Power:N0}");
                Stat("CPU", $"{ship.Cpu:N0}");
                Stat("Dron ve pet", ship.CarriesHelpers ? $"{ship.DroneBays} dron, {(ship.PetBay ? "1 pet" : "petsiz")}" : "taşımaz");
                if (state.CountShips(type) is > 0 and var own) Stat("Hangarında", $"{own} tane");
                return ("Gemi", HangarRules.MaxShips - state.Ships.Count, 1);
            }
            case ShopSection.Drones:
            {
                var drone = DroneCatalog.Get((DroneType)entry.Type);
                Stat("Slot", $"{drone.Slots} (lazer)");
                if (state.Drones.Count > 0) Stat("Dronların", $"{state.Drones.Count} tane");
                Stat("Birlikte uçan", $"en fazla {Requirements.DroneLimit(state.Skills)}");
                Stat("Taşıyanlar", $"{Carriers(ship => ship.DroneBays > 0)}");
                Stat("Kullanım", "Envantere gelir; oradan geminin ekipman penceresine sürüklenir");
                return ("Dron", HangarRules.MaxItemsPerPurchase, 1);
            }
            case ShopSection.Pet:
            {
                Stat("Gövde", $"{PetCatalog.MaxHull(state.PetLevel):N0} (seviyeyle artar)");
                Stat("Kalkan", $"{PetCatalog.MaxShield(state.PetLevel):N0} (seviyeyle artar)");
                Stat("Slotlar", $"{PetCatalog.LaserSlots(state.PetLevel)} lazer, {PetCatalog.ModuleSlots(state.PetLevel)} modül");
                Stat("Seviyesi", $"Pet Kontrolü yeteneğinin {PetCatalog.LevelsPerSkill} katı (en fazla {PetCatalog.MaxLevel}); slot açar, gövdeyi ve kalkanı artırır");
                Stat("Yakıt", "Gerekmez");
                if (state.Pets.Count > 0) Stat("Petlerin", $"{state.Pets.Count} tane");
                Stat("Taşıyanlar", $"{Carriers(ship => ship.PetBay)}");
                Stat("Kullanım", "Envantere gelir; oradan geminin ekipman penceresine sürüklenir, sonra Pet penceresinden yönetilir");
                return ("Seninle uçan yardımcı gemi", HangarRules.MaxItemsPerPurchase, 1);
            }
            case ShopSection.PetModules:
            {
                var module = (PetModule)entry.Type;
                Stat("Etkisi", PetCatalog.ModuleText(module));
                Stat("Kullanım", "Envanterden petin modül slotuna sürüklenir; bir pet aynı modülden bir tane taşır");
                if (state.SpareModules(module) is > 0 and var spare) Stat("Envanterinde", $"{spare} tane");
                return ("Pet modülü", HangarRules.MaxItemsPerPurchase, 1);
            }
            case ShopSection.Formations:
            {
                var type = (FormationType)entry.Type;
                var formation = FormationCatalog.Get(type);
                Stat("Etkisi", "Yalnızca görünüş: dronların gemi etrafındaki dizilişi");
                Stat("Kullanım", "Hızlı erişim çubuğunun Formasyonlar sekmesinden seçilir");
                return ("Dron formasyonu", state.OwnsFormation(type) ? 0 : 1, 1);
            }
            case ShopSection.LaserAmmo:
            case ShopSection.Rockets:
            {
                var type = (AmmoType)entry.Type;
                var ammo = AmmoCatalog.Get(type);
                if (ammo.IsRocket)
                {
                    Stat("Hasar", $"{ammo.Damage} (roketatarın ustalığıyla artar)");
                    Stat("Menzil", $"{CombatMath.RocketRange:F0} m");
                }
                else Stat("Hasar", $"x{ammo.DamageMultiplier:0}");
                Stat("Depoda", $"{ammo.PerUnit:N0} adet 1 birim");
                Stat("Teslim", "Bu istasyonun envanterine konur, gemi eksiğini oradan kendiliğinden tamamlar");
                return (ammo.IsRocket ? "Roket" : "Lazer cephanesi", Room(state, entry)!.Value, 100);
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
                    case ItemCategory.RocketLauncher:
                        Stat("Dolum", $"{item.ReloadMs / 1000f:0.#} sn, bir roket");
                        Stat("Menzil", $"{CombatMath.RocketRange:F0} m");
                        Stat("Kullanım", "Gemideki roketatarlar birlikte dolar (en yavaşı kadar) ve saldırırken hepsi birden, kendiliğinden atar");
                        break;
                    case ItemCategory.MiningLaser or ItemCategory.CrystalCutter:
                        var ore = item.Category == ItemCategory.MiningLaser;
                        Stat("Verim", $"Döngüde {item.Yield} birim");
                        Stat("Döngü", $"{MiningMath.BaseCycleMs / 1000f:0.#} sn");
                        Stat("Menzil", $"{MiningMath.Range:F0} m");
                        Stat("Kullanım", $"Bir madene ya da asteroide basınca gemi menzile girip kazar; {(ore ? "kristallerde" : "madenlerde")} yarı verimle çalışır");
                        break;
                }
                Stat("Güç ihtiyacı", $"{item.Power}");
                Stat("CPU ihtiyacı", $"{item.Cpu}");
                Stat("Ustalığın", UiKit.MasteryText(state.Skills, type));
                var kind = item.IsMiningTool ? "Maden aracı" : item.IsLauncher ? "Silah · Roketatar" : "Silah · Lazer";
                return (kind, HangarRules.MaxItemsPerPurchase, 1);
            }
        }
    }

    /// <summary>The player ships that carry something, by name.</summary>
    private static string Carriers(Func<ShipStats, bool> carries) =>
        string.Join(", ", ShipCatalog.PlayerShips.Select(ShipCatalog.Get).Where(carries).Select(ship => ship.Name));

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
        var ammo = _selected is { Section: ShopSection.LaserAmmo or ShopSection.Rockets };
        var listed = ammo && HasQuickBuy((AmmoType)_selected!.Value.Type, Quantity());
        _quickBuyButton.Visible = ammo && !listed;
        _quickRemoveButton.Visible = listed;
    }

    /// <summary>What is bought is put in the station's inventory (a ship in a base's hangar), so it takes being there; formations do not.</summary>
    private static string? WhyNotHere(HangarState state, ShopEntry entry) => entry.Section switch
    {
        ShopSection.Formations => null,
        ShopSection.Ships => state.AtBase ? null : "Gemi yalnızca üs istasyonunda alınır.",
        _ => state.Station != 0 ? null : "Aldığın istasyonun envanterine konur: önce bir istasyona git.",
    };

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
                ShopSection.Ships => $"En fazla {HangarRules.MaxShips} gemi.",
                ShopSection.Formations => "Bu formasyon zaten sende.",
                ShopSection.LaserAmmo or ShopSection.Rockets => $"Bir istasyonda bir cephaneden en fazla {HangarRules.MaxAmmo:N0} durur.",
                _ => "Envanter dolu.",
            };
        else if (LockOf(state, entry) is { } locked) why = locked;
        else if (WhyNotHere(state, entry) is { } away) why = away;
        else if (state.Balance(currency) < total) why = currency == Currency.Eter ? "Eterin yetmiyor." : "Kredin yetmiyor.";
        _buyButton.Disabled = why is not null;
        _buyButton.TooltipText = why ?? "";
        _buyButton.Text = free ? "Bedava"
            : entry.Section is ShopSection.Ships or ShopSection.Formations ? "Satın Al"
            : $"Satın Al ({count:N0})";
    }

    private int Quantity() => _quantity.Visible ? _quantity.Current() : 1;

    private void OnQuickBuyPressed()
    {
        if (_selected is not { Section: ShopSection.LaserAmmo or ShopSection.Rockets } entry) return;
        var count = Quantity();
        QuickBuyAdded?.Invoke((AmmoType)entry.Type, count);
        UpdateQuickButtons();
    }

    private void OnQuickRemovePressed()
    {
        if (_selected is not { Section: ShopSection.LaserAmmo or ShopSection.Rockets } entry) return;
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
                _hangar.Send(HangarActionType.BuyPet, 0, count);
                break;
            case ShopSection.PetModules:
                _hangar.Send(HangarActionType.BuyPetModule, entry.Type, count);
                break;
            case ShopSection.LaserAmmo:
            case ShopSection.Rockets:
                _hangar.Send(HangarActionType.BuyAmmo, entry.Type, count);
                break;
            default:
                _hangar.Send(HangarActionType.BuyItem, entry.Type, count);
                break;
        }
    }
}
