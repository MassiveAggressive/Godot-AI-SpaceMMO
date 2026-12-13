using System;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The shop (B): ships, items, ammunition and drones as cards with their values and price. Opens anywhere to look; buying
/// works only at the station. Buttons the shared <see cref="HangarRules"/> would refuse are disabled; the server
/// checks again and the window shows its refusals. Debug builds have a test-credits button.
/// </summary>
[GlobalClass]
public partial class ShopWindow : HudWindow
{
    public const int ShipsTab = 0;
    public const int ItemsTab = 1;
    public const int AmmoTab = 2;
    public const int DronesTab = 3;

    private const int DevGrantCredits = 50_000;
    private const float CardStep = 258;

    private PlayerHangar _hangar = null!;
    private Func<bool> _isDocked = () => false;
    private bool _shownDocked;

    private Label _stationNote = null!;
    private Label _credits = null!;
    private Label _message = null!;
    private TabContainer _tabs = null!;
    private GridContainer _ships = null!;
    private GridContainer _items = null!;
    private GridContainer _ammo = null!;
    private GridContainer _drones = null!;

    public override void _Ready()
    {
        base._Ready();
        var main = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(main);

        var header = UiKit.Row();
        _stationNote = UiKit.Label("", 14);
        _stationNote.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _credits = UiKit.Label("", 17, UiStyle.Amber);
        header.AddChild(_stationNote);
        if (OS.IsDebugBuild())
            header.AddChild(UiKit.Button($"Test: +{DevGrantCredits:N0} kredi",
                () => _hangar.Send(HangarActionType.DevGrantCredits, DevGrantCredits)));
        header.AddChild(_credits);
        main.AddChild(header);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        main.AddChild(_tabs);
        _ships = AddTab("Gemiler");
        _items = AddTab("Eşyalar");
        _ammo = AddTab("Cephane");
        _drones = AddTab("Dronlar");

        _message = UiKit.Label("", 14, UiStyle.Bad);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.CustomMinimumSize = new Vector2(0, 20);
        main.AddChild(_message);
    }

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
        if (what != NotificationResized || _ships is null) return;
        // As many cards side by side as the window's width takes.
        var columns = Mathf.Clamp((int)((Size.X - 50) / CardStep), 1, 8);
        _ships.Columns = _items.Columns = _ammo.Columns = _drones.Columns = columns;
    }

    private void ShowMessage(string message)
    {
        if (Visible) _message.Text = message;
    }

    private GridContainer AddTab(string name)
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        var scroll = UiKit.Scroll(grid);
        scroll.Name = name;
        _tabs.AddChild(scroll);
        return grid;
    }

    private void Refresh()
    {
        if (!Visible) return;
        _shownDocked = _isDocked();
        if (_hangar?.State is not { } state)
        {
            _stationNote.Text = "Mağaza bilgisi bekleniyor...";
            return;
        }
        _credits.Text = $"Kredi: {state.Credits:N0}";
        _stationNote.Text = _shownDocked
            ? "Üs istasyonundasın: alışveriş yapabilirsin."
            : "Alışveriş yalnızca üs istasyonunda yapılır.";
        _stationNote.AddThemeColorOverride("font_color", _shownDocked ? UiStyle.Good : UiStyle.Amber);
        FillShips(state);
        FillItems(state);
        FillAmmo(state);
        FillDrones(state);
    }

    private void FillShips(HangarState state)
    {
        UiKit.Clear(_ships);
        foreach (var type in ShipCatalog.PlayerShips)
        {
            var ship = ShipCatalog.Get(type);
            var info = $"Gövde {ship.MaxHull:N0}\nHız {ship.Speed:F0} m/s\n{ship.LaserSlots} lazer, {ship.GeneratorSlots} jeneratör slotu";
            var button = state.Owns(type)
                ? Disabled("Hangarında")
                : Buy($"Satın Al ({ship.Price:N0})", HangarActionType.BuyShip, (int)type, 0, state.Credits >= ship.Price);
            _ships.AddChild(Card("Ship", UiStyle.Heading, ship.Name, info, button));
        }
    }

    private void FillItems(HangarState state)
    {
        UiKit.Clear(_items);
        var full = state.Items.Count >= HangarRules.MaxItems;
        foreach (var type in ItemCatalog.All)
        {
            var item = ItemCatalog.Get(type);
            var kind = item.Category switch
            {
                ItemCategory.Laser => "Lazer slotuna takılır",
                _ => "Jeneratör slotuna takılır",
            };
            var icon = item.Category switch
            {
                ItemCategory.Laser => "Laser",
                ItemCategory.Shield => "Shield",
                _ => "Engine",
            };
            var button = Buy($"Satın Al ({item.Price:N0})", HangarActionType.BuyItem, (int)type, 0,
                !full && state.Credits >= item.Price);
            if (full) button.TooltipText = "Envanter dolu.";
            _items.AddChild(Card(icon, UiStyle.TierColor(type), item.Name,
                $"{HangarWindow.ItemEffect(item, 0)}\n{kind}", button));
        }
    }

    private void FillAmmo(HangarState state)
    {
        UiKit.Clear(_ammo);
        foreach (var type in AmmoCatalog.All)
        {
            var ammo = AmmoCatalog.Get(type);
            if (ammo.IsUnlimited)
            {
                _ammo.AddChild(Card("Ammo", UiStyle.TextDim, $"{ammo.Name} (x{ammo.DamageMultiplier:0})",
                    "Sınırsız ve bedava.\nDiğer cephane bitince buna geçilir."));
                continue;
            }
            var info = $"x{ammo.DamageMultiplier:0} hasar\nElinde: {state.AmmoCount(type):N0} mermi\n" +
                       $"Mermisi {ammo.PricePerRound} kredi; her atışta lazer başına bir mermi";
            _ammo.AddChild(Card("Ammo", type == AmmoType.Plasma ? UiStyle.Amber : UiStyle.Good,
                $"{ammo.Name} (x{ammo.DamageMultiplier:0})", info,
                Buy("+100", HangarActionType.BuyAmmo, (int)type, 100, state.Credits >= ammo.PricePerRound * 100),
                Buy("+1000", HangarActionType.BuyAmmo, (int)type, 1000, state.Credits >= ammo.PricePerRound * 1000)));
        }
    }

    private void FillDrones(HangarState state)
    {
        UiKit.Clear(_drones);
        var full = state.Drones.Count >= HangarRules.MaxDrones;
        foreach (var type in DroneCatalog.All)
        {
            var drone = DroneCatalog.Get(type);
            var info = $"{drone.Slots} slot: lazer veya kalkan jeneratörü\nGeminin etrafında uçar, hangi gemide olursan " +
                       $"seninle gelir.\nDronların: {state.Drones.Count} / {HangarRules.MaxDrones}";
            var button = Buy($"Satın Al ({drone.Price:N0})", HangarActionType.BuyDrone, (int)type, 0,
                !full && state.Credits >= drone.Price);
            if (full) button.TooltipText = $"En fazla {HangarRules.MaxDrones} dron.";
            _drones.AddChild(Card("Drone", type == DroneType.Sentinel ? UiStyle.Amber : UiStyle.Accent, drone.Name, info,
                button));
        }
    }

    private static Control Card(string icon, Color tint, string title, string info, params Button[] buttons)
    {
        var column = UiKit.Column(6);
        var top = UiKit.Row(10);
        top.AddChild(new TextureRect
        {
            Texture = UiStyle.Icon(icon),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(44, 44),
            Modulate = tint,
        });
        var name = UiKit.Label(title, 16, UiStyle.Heading, wrap: true);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(name);
        column.AddChild(top);
        var text = UiKit.Label(info, 13, UiStyle.Text, wrap: true);
        text.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(text);
        if (buttons.Length > 0)
        {
            var row = UiKit.Row(6);
            foreach (var button in buttons)
            {
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.AddChild(button);
            }
            column.AddChild(row);
        }
        var card = UiKit.Inset(column, 10);
        card.CustomMinimumSize = new Vector2(250, 170);
        card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return card;
    }

    private Button Buy(string text, HangarActionType action, int arg, int count, bool affordable)
    {
        var button = UiKit.Button(text, () =>
        {
            _message.Text = "";
            _hangar.Send(action, arg, count);
        });
        button.Disabled = !_shownDocked || !affordable;
        if (!_shownDocked) button.TooltipText = "Yalnızca üs istasyonunda.";
        else if (!affordable) button.TooltipText = "Kredin yetmiyor.";
        return button;
    }

    private static Button Disabled(string text)
    {
        var button = UiKit.Button(text);
        button.Disabled = true;
        return button;
    }
}
