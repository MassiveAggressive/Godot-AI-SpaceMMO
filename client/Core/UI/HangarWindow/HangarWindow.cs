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
/// The hangar (H): the ship flown and those parked at this station, as cards (several of a model are numbered); a line says
/// how many wait at other stations and opens the <see cref="AssetsWindow"/>. The selected one's values with
/// its own equipment, "Aktif Et" (fly it; greyed on the ship flown) and under it "Düzenle", which opens that ship in the
/// <see cref="EquipmentWindow"/> (the ship need not be the one flown);
/// while the equipment is open, selecting another ship shows that one there. Under the cards are the last ships lost, each
/// with a button that buys it again with everything that was on it. Opens anywhere to look; changes are made only at the
/// station (the server checks again and the window shows its refusals).
/// </summary>
[GlobalClass]
public partial class HangarWindow : HudWindow
{
    private PlayerHangar _hangar = null!;
    private HangarDesk _desk = null!;
    private bool _shownDocked;
    private int _shownVersion = -1;
    private (long Credits, long Eter) _shownCredits;

    private HFlowContainer _cards = null!;
    private Button _elsewhere = null!;
    private Button _starter = null!;
    private Control _lossPanel = null!;
    private VBoxContainer _lossRows = null!;
    private ShipId? _selectedShip;
    private Label _shipName = null!;
    private Label _shipState = null!;
    private VBoxContainer _shipBonuses = null!;
    private GridContainer _shipStats = null!;
    private Button _useShip = null!;
    private Label _message = null!;

    /// <summary>"Düzenle": the ship is to be shown in the equipment window.</summary>
    public event Action<ShipId>? EditRequested;
    /// <summary>The ships at other stations are asked for.</summary>
    public event Action? AssetsRequested;
    /// <summary>Another ship was selected here.</summary>
    public event Action<ShipId>? Selected;

    public override void _Ready()
    {
        base._Ready();
        var page = UiKit.Row(14);
        Frame.GetNode<Control>("Body").AddChild(page);

        var left = UiKit.Column(10);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cards = new HFlowContainer();
        _cards.AddThemeConstantOverride("h_separation", 6);
        _cards.AddThemeConstantOverride("v_separation", 6);
        left.AddChild(UiKit.Scroll(_cards));
        _elsewhere = UiKit.Button("", () => AssetsRequested?.Invoke(), 26);
        _elsewhere.TooltipText = "Hangi istasyonda ne olduğunu gösterir.";
        left.AddChild(_elsewhere);
        _starter = UiKit.Button("Çaylak Al", () =>
        {
            Speak();
            _selectedShip = null;
            _hangar.Send(HangarActionType.TakeStarter, 0);
        }, 26);
        left.AddChild(_starter);
        _lossRows = UiKit.Column(6);
        _lossPanel = _lossRows;
        left.AddChild(_lossPanel);
        page.AddChild(left);

        page.AddChild(new VSeparator());
        var details = UiKit.Column(8);
        details.CustomMinimumSize = new Vector2(300, 0);
        _shipName = UiKit.Label("", 18, UiStyle.Heading);
        _shipState = UiKit.Label("", 12, UiStyle.TextDim);
        _shipState.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _shipState.HorizontalAlignment = HorizontalAlignment.Right;
        var title = UiKit.Row(8);
        title.AddChild(_shipName);
        title.AddChild(_shipState);
        details.AddChild(title);
        _shipStats = UiKit.StatGrid();
        _shipBonuses = UiKit.Column(3);
        var more = UiKit.Column(10);
        more.AddChild(_shipStats);
        more.AddChild(_shipBonuses);
        details.AddChild(UiKit.Scroll(more));
        _message = UiKit.Label("", 13, UiStyle.Bad, wrap: true);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        details.AddChild(_message);
        // Always both, in the same places.
        _useShip = UiKit.Button("Aktif Et", OnUseShipPressed, 30);
        details.AddChild(_useShip);
        var edit = UiKit.Button("Düzenle", OnEditShipPressed, 30);
        edit.TooltipText = "Bu geminin ekipmanını açar; gemiyi etkin etmez.";
        details.AddChild(edit);
        page.AddChild(details);
    }

    public void Setup(PlayerHangar hangar, HangarDesk desk)
    {
        _hangar = hangar;
        _desk = desk;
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

    protected override void OnOpened()
    {
        ShowMessage("");
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (Visible && _desk is not null && _desk.Docked != _shownDocked) Refresh();
    }

    /// <summary>
    /// Built again only when what the pilot owns or may use changed (<see cref="PlayerHangar.Version"/>); a reward in a
    /// fight changes at most what can be bought again.
    /// </summary>
    private void OnHangarChanged()
    {
        if (!Visible || _hangar.State is not { } state) return;
        if (_hangar.Version != _shownVersion) Refresh();
        else if (state.Losses.Count > 0 && _shownCredits != (state.Credits, state.Eter)) FillLosses(state);
    }

    private void ShowMessage(string message)
    {
        if (message.Length > 0 && (!Visible || _desk.Speaker != this)) return;
        _message.Text = message;
        _message.Visible = message.Length > 0;
    }

    private void Refresh()
    {
        if (!Visible || _hangar.State is not { } state) return;
        _shownDocked = _desk.Docked;
        _shownVersion = _hangar.Version;
        if (_selectedShip is not { } selected || !state.ShipHere(selected)) _selectedShip = selected = state.ActiveShip;
        FillCards(state, selected);
        FillDetails(state, selected);
        FillLosses(state);
        _starter.Visible = state.ActiveType != ShipType.Starter;
        _starter.Disabled = !_shownDocked;
        _starter.TooltipText = _shownDocked ? "Bedava bir Çaylak'a (burada duran varsa ona) biner, bu gemiyi burada bırakırsın. Başka istasyondaki gemilerine gitmek için."
            : "Yalnızca üs istasyonunda.";
    }

    private void FillCards(HangarState state, ShipId selected)
    {
        UiKit.Clear(_cards);
        var order = ShipCatalog.PlayerShips.ToList();
        var away = state.Ships.Count(owned => !state.ShipHere(owned.Id));
        _elsewhere.Visible = away > 0;
        _elsewhere.Text = $"Başka istasyonlarda {away} gemi";
        foreach (var owned in state.Ships.Where(owned => state.ShipHere(owned.Id)).OrderBy(owned => order.IndexOf(owned.Type)))
        {
            var (id, type) = (owned.Id, owned.Type);
            var active = state.ActiveShip == id;
            var card = new Button
            {
                Text = active ? $"{state.ShipName(id)}\netkin" : state.ShipName(id),
                Icon = UiStyle.Icon("Ship"),
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Top,
                ToggleMode = true,
                ThemeTypeVariation = UiStyle.RowButton,
                ButtonPressed = id == selected,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(112, 104),
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            card.AddThemeConstantOverride("icon_max_width", 48);
            card.AddThemeFontSizeOverride("font_size", 12);
            if (active) card.AddThemeColorOverride("font_color", UiStyle.Accent);
            foreach (var look in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" })
                card.AddThemeColorOverride(look, ShipTint(type));
            if (UiKit.LockText(state.Skills, Requirements.For(type)) is { } locked)
            {
                card.TooltipText = locked;
                card.Modulate = new Color(1, 1, 1, 0.55f);
                var padlock = UiKit.Lock(16);
                padlock.Position = new Vector2(6, 6);
                card.AddChild(padlock);
            }
            card.Pressed += () => Select(id);
            _cards.AddChild(card);
        }
    }

    private void Select(ShipId ship)
    {
        ShowMessage("");
        _selectedShip = ship;
        Refresh();
        Selected?.Invoke(ship);
    }

    private void FillDetails(HangarState state, ShipId selected)
    {
        var model = state.TypeOf(selected);
        var isActive = state.ActiveShip == selected;
        _shipName.Text = state.ShipName(selected);
        _shipState.Text = isActive ? "uçtuğun gemi" : "bu istasyonda";
        ShipValues.Fill(_shipStats, state, selected);
        FillShipBonuses(state, model);

        var shipLock = UiKit.LockText(state.Skills, Requirements.For(model));
        _useShip.Text = isActive ? "Etkin" : "Aktif Et";
        _useShip.Disabled = isActive || !_shownDocked || shipLock is not null;
        _useShip.TooltipText = isActive ? "Şu an bu gemiyle uçuyorsun."
            : shipLock ?? (_shownDocked ? "" : "Gemi yalnızca üs istasyonunda değiştirilir.");
    }

    /// <summary>The last ships lost, newest first, each with what was on it, its price and the button to buy it all again.</summary>
    private void FillLosses(HangarState state)
    {
        UiKit.Clear(_lossRows);
        _shownCredits = (state.Credits, state.Eter);
        _lossPanel.Visible = state.Losses.Count > 0;
        if (state.Losses.Count == 0) return;
        _lossRows.AddChild(new HSeparator());
        _lossRows.AddChild(LossTitle());
        foreach (var loss in Enumerable.Reverse(state.Losses))
        {
            var price = HangarRules.RebuyPrice(loss);
            var parts = new List<string>();
            if (loss.Items.Count > 0) parts.Add($"{loss.Items.Count} silah");
            if (loss.Drones.Count > 0) parts.Add($"{loss.Drones.Count} dron");
            if (loss.Pet is not null) parts.Add("pet");
            var row = UiKit.Row(8);
            var text = UiKit.Column(0);
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            text.AddChild(UiKit.Label($"{ShipCatalog.Get(loss.Type).Name}{(parts.Count > 0 ? $" · {string.Join(", ", parts)}" : "")}", 14));
            text.AddChild(UiKit.Label(UiKit.Money(price), 12, UiStyle.TextDim));
            text.TooltipText = LossText(loss);
            text.MouseFilter = MouseFilterEnum.Stop;
            row.AddChild(text);
            var poor = state.Credits < price.Credits || state.Eter < price.Eter;
            var buy = UiKit.Button("Yeniden Al", () =>
            {
                Speak();
                _selectedShip = loss.Ship;
                _hangar.Rebuy(loss);
            });
            buy.Disabled = poor || !_shownDocked;
            buy.TooltipText = !_shownDocked ? "Yalnızca üs istasyonunda alınır."
                : poor ? $"Eksik: {UiKit.Money(new Payment(Math.Max(0, price.Credits - state.Credits), Math.Max(0, price.Eter - state.Eter)))}"
                : "Hepsini satın alır, eski yerlerine takar ve bu gemiyi etkin eder.";
            row.AddChild(buy);
            _lossRows.AddChild(row);
        }
    }

    private static Label LossTitle()
    {
        var title = UiKit.Label("Kaybedilenler", 13, UiStyle.Text);
        title.TooltipText = "Sigorta yalnızca geminin kendisini öder. Üstündekilerin yarısı kadarı enkazda kalır, onu ilk alan alır; ötesi kaybolur.\n"
            + "Yeniden Al her şeyi mağaza fiyatından alır.";
        title.MouseFilter = MouseFilterEnum.Pass;
        return title;
    }

    /// <summary>Everything that was on a lost ship, a line for each kind.</summary>
    private static string LossText(ShipLoss loss) => string.Join("\n",
        new[] { ShipCatalog.Get(loss.Type).Name }
            .Concat(loss.Items.GroupBy(item => item.Type).Select(group => $"{group.Count()} × {ItemCatalog.Get(group.Key).Name}"))
            .Concat(loss.Drones.GroupBy(drone => drone.Type).Select(group => $"{group.Count()} × {DroneCatalog.Get(group.Key).Name} dronu"))
            .Concat(loss.Pet is { } pet ? pet.Fitted.Select(PetCatalog.ModuleName).Prepend(PetCatalog.Name) : []));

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

    private void OnEditShipPressed()
    {
        if (_selectedShip is { } ship) EditRequested?.Invoke(ship);
    }

    private void OnUseShipPressed()
    {
        if (_selectedShip is not { } ship) return;
        Speak();
        _hangar.Send(HangarActionType.ActivateShip, ship.Value);
    }

    /// <summary>A command goes out: what the server says about it shows here.</summary>
    private void Speak()
    {
        _desk.Speaker = this;
        ShowMessage("");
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
}
