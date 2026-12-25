using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The pet panel (L), small and fixed in size: on the left the pet's picture with its level; on the right its name,
/// where it is (in space or in the hangar) and its hull and shield bars. Below: the launch / call back
/// button, a button that opens the ship's equipment and the inventory, the module it uses (its fitted modules,
/// or none: it only follows) and, while the collecting module is chosen, what it collects. It shows the pet put with the
/// ship flown; without one it points to the equipment, and without any pet to the shop.
/// </summary>
[GlobalClass]
public partial class PetWindow : HudWindow
{
    private const double RefreshSeconds = 0.25;
    private const float PortraitSize = 58;
    private const float ButtonSize = 28;
    private static readonly Color HullColor = new(0.35f, 0.85f, 0.45f);
    private static readonly Color ShieldColor = new(0.35f, 0.6f, 1f);

    /// <summary>The player wants to change the pet's equipment or put one with the ship (the equipment and the inventory).</summary>
    public event Action? EquipmentRequested;

    /// <summary>The player without a pet wants to buy one (the shop, on its pet menu).</summary>
    public event Action? ShopRequested;

    private PlayerHangar _hangar = null!;
    private PetControl _pet = null!;
    private double _untilRefresh;

    private Control _owned = null!;
    private Control _none = null!;
    private Label _whyNone = null!;
    private Button _getOne = null!;
    private bool _hasSpare;
    private Label _level = null!;
    private Label _status = null!;
    private ProgressBar _hull = null!;
    private Label _hullText = null!;
    private ProgressBar _shield = null!;
    private Label _shieldText = null!;
    private Button _power = null!;
    private OptionButton _module = null!;
    private Button _collect = null!;
    /// <summary>What the collecting pet picks up, sorted into tabs (<see cref="PetCatalog.CollectTabs"/>).</summary>
    private PopupPanel _collectPopup = null!;
    private readonly Dictionary<PetCollectGroup, CheckBox> _collectChecks = new();

    public override void _Ready()
    {
        base._Ready();
        var body = Frame.GetNode<Control>("Body");
        var root = UiKit.Column(6);
        root.CustomMinimumSize = new Vector2(200, 0);
        body.AddChild(root);

        _owned = BuildOwned();
        root.AddChild(_owned);

        var none = UiKit.Column(8);
        _whyNone = UiKit.Label("", 13, UiStyle.TextDim, wrap: true);
        _whyNone.CustomMinimumSize = new Vector2(190, 0); // wrapped text needs a width to know its height
        none.AddChild(_whyNone);
        _getOne = UiKit.Button("", () =>
        {
            if (_hasSpare) EquipmentRequested?.Invoke();
            else ShopRequested?.Invoke();
        }, ButtonSize);
        _getOne.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        none.AddChild(_getOne);
        _none = none;
        root.AddChild(_none);
    }

    private Control BuildOwned()
    {
        var column = UiKit.Column(6);

        var top = UiKit.Row(8);
        var portrait = new PanelContainer { CustomMinimumSize = new Vector2(PortraitSize, PortraitSize) };
        portrait.AddThemeStyleboxOverride("panel", UiStyle.InsetBox(0));
        portrait.AddChild(new TextureRect
        {
            Texture = UiStyle.Icon("Pet"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Modulate = ItemCell.PetTint,
        });
        _level = UiKit.Label("", 12, UiStyle.Amber);
        _level.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _level.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        _level.AddThemeColorOverride("font_outline_color", Colors.Black);
        _level.AddThemeConstantOverride("outline_size", 4);
        portrait.AddChild(_level);
        top.AddChild(portrait);

        var info = UiKit.Column(4);
        info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var titles = UiKit.Row(6);
        var name = UiKit.Label(PetCatalog.Name, 14, UiStyle.Heading);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titles.AddChild(name);
        _status = UiKit.Label("", 11, UiStyle.TextDim);
        titles.AddChild(_status);
        info.AddChild(titles);
        (_hull, _hullText) = UiKit.TextBar(HullColor, 14, 11);
        info.AddChild(IconRow("Hull", HullColor, "Gövde", _hull));
        (_shield, _shieldText) = UiKit.TextBar(ShieldColor, 14, 11);
        info.AddChild(IconRow("Shield", ShieldColor, "Kalkan", _shield));
        top.AddChild(info);
        column.AddChild(top);

        var bottom = UiKit.Row(4);
        _power = IconButton("Power", "", () =>
        {
            if (_pet.Pet is { } pet) _pet.Launch(!pet.Out);
        });
        bottom.AddChild(_power);
        bottom.AddChild(IconButton("Equipment", "Ekipman: petin lazerleri ve modülleri",
            () => EquipmentRequested?.Invoke()));
        _module = new OptionButton
        {
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FitToLongestItem = false,
            ClipText = true,
            CustomMinimumSize = new Vector2(0, ButtonSize),
        };
        _module.AddThemeFontSizeOverride("font_size", 12);
        _module.AddItem(PetCatalog.ModuleName(PetModule.None), (int)PetModule.None);
        foreach (var module in PetCatalog.Modules) _module.AddItem(PetCatalog.ModuleName(module), (int)module);
        // Choosing a module while the pet is in launches it with that module.
        _module.ItemSelected += index =>
        {
            var module = (PetModule)_module.GetItemId((int)index);
            if (_pet.IsOut || module == PetModule.None) _pet.SetModule(module);
            else _pet.LaunchWith(module);
        };
        bottom.AddChild(_module);
        _collect = new Button
        {
            Icon = UiStyle.Icon("Material"),
            ExpandIcon = true,
            CustomMinimumSize = new Vector2(ButtonSize, ButtonSize),
            TooltipText = "Toplanacaklar",
            FocusMode = FocusModeEnum.None,
        };
        FitIcon(_collect);
        _collect.AddThemeColorOverride("icon_normal_color", UiStyle.Good);
        _collect.Pressed += OnCollectButton;
        bottom.AddChild(_collect);
        _collectPopup = new PopupPanel();
        var tabs = new TabContainer { CustomMinimumSize = new Vector2(220, 0) };
        foreach (var tab in PetCatalog.CollectTabs)
        {
            var list = UiKit.Column(4);
            list.Name = tab;
            foreach (var group in PetCatalog.CollectGroups)
            {
                if (PetCatalog.TabOf(group) != tab) continue;
                var check = new CheckBox { Text = PetCatalog.GroupName(group), FocusMode = FocusModeEnum.None };
                var bit = group;
                check.Toggled += on => OnCollectToggled(bit, on);
                list.AddChild(check);
                _collectChecks[group] = check;
            }
            tabs.AddChild(list);
        }
        _collectPopup.AddChild(tabs);
        AddChild(_collectPopup);
        column.AddChild(bottom);
        return column;
    }

    private static Control IconRow(string icon, Color tint, string tooltip, Control bar)
    {
        var row = UiKit.Row(6);
        row.AddChild(new TextureRect
        {
            Texture = UiStyle.Icon(icon),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(15, 15),
            Modulate = tint,
            TooltipText = tooltip,
        });
        bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(bar);
        return row;
    }

    private static Button IconButton(string icon, string tooltip, Action pressed)
    {
        var button = new Button
        {
            Icon = UiStyle.Icon(icon),
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(ButtonSize, ButtonSize),
            TooltipText = tooltip,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        FitIcon(button);
        button.Pressed += pressed;
        return button;
    }

    /// <summary>The theme's side margins are for texts; they would leave an icon almost no room.</summary>
    private static void FitIcon(Button button)
    {
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            var box = UiStyle.ButtonBox(state);
            box.SetContentMarginAll(5);
            button.AddThemeStyleboxOverride(state, box);
        }
    }

    public void Setup(PlayerHangar hangar, PetControl pet)
    {
        _hangar = hangar;
        _pet = pet;
        _hangar.Changed += Refresh;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is not null) _hangar.Changed -= Refresh;
    }

    protected override void OnOpened() => Refresh();

    public override void _Process(double delta)
    {
        if (!Visible || _hangar is null) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        Refresh();
    }

    private void Refresh()
    {
        if (!Visible || _owned is null || _hangar is null) return;
        var pet = _pet.Pet;
        var owned = pet is not null;
        var none = pet is null && _hangar.State is not null;
        var spare = _hangar.State is { Pets.Count: > 0 };
        if (none)
        {
            _whyNone.Text = spare ? _pet.WhyNone : "Petin yok. Seninle uçan, savaşan ve toplayan bir yardımcı gemi.";
            _getOne.Text = spare ? "Ekipmanı Aç" : "Mağazada Gör";
        }
        if (_owned.Visible != owned || _none.Visible != none || _hasSpare != spare)
        {
            _hasSpare = spare;
            _owned.Visible = owned;
            _none.Visible = none;
            CallDeferred(Control.MethodName.ResetSize); // as small as what is shown now
        }
        if (pet is null) return;

        _level.Text = $"Sv {_hangar.State!.PetLevel}";
        var ship = _pet.Ship;
        _status.Text = ship is not null ? "Uzayda" : pet.Out ? "Çıkıyor..." : "Gemide";
        var maxHull = ship?.Stats.MaxHull ?? PetCatalog.MaxHull(_hangar.State!.PetLevel);
        var hull = ship?.HullPoints ?? maxHull;
        UiKit.SetBar(_hull, hull, maxHull);
        _hullText.Text = $"{hull:N0} / {maxHull:N0}";
        var maxShield = ship?.Stats.MaxShield ?? 0;
        UiKit.SetBar(_shield, ship?.ShieldPoints ?? 0, maxShield);
        _shieldText.Text = ship is null ? "-" : maxShield == 0 ? "Kalkan yok" : $"{ship.ShieldPoints:N0} / {maxShield:N0}";

        _power.TooltipText = pet.Out ? "Geri çağır" : "Uzaya çıkar";
        _power.Modulate = pet.Out ? UiStyle.Good : Colors.White;

        for (var i = 0; i < _module.ItemCount; i++)
        {
            var module = (PetModule)_module.GetItemId(i);
            var usable = module == PetModule.None || pet.Fitted.Contains(module);
            _module.SetItemDisabled(i, !usable);
            _module.SetItemTooltip(i, usable ? PetCatalog.ModuleText(module)
                : _hangar.State!.PetModules.GetValueOrDefault(module) > 0 ? "Önce envanterden petin modül slotuna sürükle."
                : "Bu modül sende yok (mağaza: Pet ▸ Modüller).");
            if (module == pet.ActiveModule && _module.Selected != i) _module.Select(i);
        }
        _module.TooltipText = PetCatalog.ModuleText(pet.ActiveModule);

        _collect.Visible = pet.ActiveModule == PetModule.Collect;
        foreach (var (group, check) in _collectChecks)
            check.SetPressedNoSignal((pet.CollectGroups & group) != 0);
    }

    /// <summary>The list of what is collected opens under its button.</summary>
    private void OnCollectButton()
    {
        var at = _collect.GetScreenTransform() * new Vector2(0, _collect.Size.Y + 2);
        _collectPopup.Position = new Vector2I((int)at.X, (int)at.Y);
        _collectPopup.Popup();
    }

    private void OnCollectToggled(PetCollectGroup group, bool on)
    {
        if (_pet.Pet is not { } pet) return;
        _pet.SetCollect(on ? pet.CollectGroups | group : pet.CollectGroups & ~group);
    }
}
