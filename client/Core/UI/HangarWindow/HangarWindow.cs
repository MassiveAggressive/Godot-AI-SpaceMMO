using System;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Shop and hangar, open at the station: ships (buy, switch), equipment of the active ship and storage (fit,
/// remove, upgrade), the item shop and ammunition. Buttons the shared <see cref="HangarRules"/> would refuse are
/// disabled; the server checks again and the window shows its refusals.
/// </summary>
[GlobalClass]
public partial class HangarWindow : PanelContainer
{
    private const int DevGrantCredits = 50_000;

    [Export] public Label CreditsLabel { get; set; } = null!;
    [Export] public Label StatsLabel { get; set; } = null!;
    [Export] public Button CloseButton { get; set; } = null!;
    [Export] public Button DevGrantButton { get; set; } = null!;
    [Export] public VBoxContainer ShipsList { get; set; } = null!;
    [Export] public Label SlotsLabel { get; set; } = null!;
    [Export] public VBoxContainer EquippedList { get; set; } = null!;
    [Export] public VBoxContainer StorageList { get; set; } = null!;
    [Export] public VBoxContainer ShopList { get; set; } = null!;
    [Export] public VBoxContainer AmmoList { get; set; } = null!;
    [Export] public Label MessageLabel { get; set; } = null!;
    [Export] public TabContainer Tabs { get; set; } = null!;

    private PlayerHangar Hangar { get; set; } = null!;

    public override void _Ready()
    {
        CloseButton.Pressed += Close;
        DevGrantButton.Pressed += OnDevGrantPressed;
        DevGrantButton.Visible = OS.IsDebugBuild();
        DevGrantButton.Text = $"Test: +{DevGrantCredits:N0} kredi";
        Visible = false;
    }

    /// <summary>Connects the window to the player's hangar (which lives in the space scene, outside the HUD).</summary>
    public void Setup(PlayerHangar hangar)
    {
        Hangar = hangar;
        Hangar.Changed += Refresh;
        Hangar.Refused += ShowMessage;
    }

    public override void _ExitTree()
    {
        if (Hangar is null) return;
        Hangar.Changed -= Refresh;
        Hangar.Refused -= ShowMessage;
    }

    public void Open(int tab = -1)
    {
        if (tab >= 0 && tab < Tabs.GetTabCount()) Tabs.CurrentTab = tab;
        MessageLabel.Text = "";
        Visible = true;
        Refresh();
    }

    public void Close() => Visible = false;

    private void ShowMessage(string message)
    {
        MessageLabel.Text = message;
        MessageLabel.Modulate = new Color(1f, 0.55f, 0.5f);
    }

    private void Refresh()
    {
        if (!Visible) return;
        if (Hangar.State is not { } state)
        {
            Close();
            return;
        }

        var stats = LoadoutMath.Compute(state);
        CreditsLabel.Text = $"Kredi: {state.Credits:N0}";
        StatsLabel.Text = $"{stats.Name}  |  Gövde {stats.MaxHull:N0}  |  Kalkan {stats.MaxShield:N0}  |  " +
                          $"Hasar {stats.LaserDamageMin}-{stats.LaserDamageMax}  |  Hız {stats.Speed:F1} m/s";

        FillShips(state);
        FillEquipment(state);
        FillShop(state);
        FillAmmo(state);
    }

    private void FillShips(HangarState state)
    {
        Clear(ShipsList);
        foreach (var type in ShipCatalog.PlayerShips)
        {
            var ship = ShipCatalog.Get(type);
            var text = $"{ship.Name}\nGövde {ship.MaxHull:N0}, hız {ship.Speed:F0}, " +
                       $"{ship.LaserSlots} lazer ve {ship.GeneratorSlots} jeneratör slotu";
            if (state.ActiveShip == type)
                AddRow(ShipsList, text, Disabled("Kullanılıyor"));
            else if (state.Owns(type))
                AddRow(ShipsList, text, Action("Kullan", HangarActionType.ActivateShip, (int)type));
            else
                AddRow(ShipsList, text, Action($"Satın Al ({ship.Price:N0})", HangarActionType.BuyShip, (int)type,
                    enabled: state.Credits >= ship.Price));
        }
    }

    private void FillEquipment(HangarState state)
    {
        var ship = ShipCatalog.Get(state.ActiveShip);
        var lasers = state.ItemsOn(state.ActiveShip).Count(i => ItemCatalog.Get(i.Type).UsesLaserSlot);
        var generators = state.ItemsOn(state.ActiveShip).Count() - lasers;
        SlotsLabel.Text = $"{ship.Name}: lazer {lasers}/{ship.LaserSlots}, jeneratör {generators}/{ship.GeneratorSlots}";

        Clear(EquippedList);
        foreach (var item in state.ItemsOn(state.ActiveShip).OrderBy(i => i.Type))
            AddRow(EquippedList, Describe(item), UpgradeButton(state, item),
                Action("Çıkar", HangarActionType.Unequip, item.Id));
        if (EquippedList.GetChildCount() == 0) AddRow(EquippedList, "Bu gemide takılı eşya yok.");

        Clear(StorageList);
        foreach (var item in state.Items.Where(i => i.EquippedOn != state.ActiveShip).OrderBy(i => i.Type))
        {
            var where = item.EquippedOn is { } other ? $"{ShipCatalog.Get(other).Name} gemisinde" : "Depoda";
            var stats = ItemCatalog.Get(item.Type);
            var free = HangarRules.UsedSlots(state, state.ActiveShip, stats) <
                       HangarRules.SlotsFor(state.ActiveShip, stats);
            AddRow(StorageList, $"{Describe(item)}\n{where}", UpgradeButton(state, item),
                Action("Tak", HangarActionType.Equip, item.Id, enabled: free));
        }
        if (StorageList.GetChildCount() == 0) AddRow(StorageList, "Depo boş. Mağazadan eşya alabilirsin.");
    }

    private void FillShop(HangarState state)
    {
        Clear(ShopList);
        var full = state.Items.Count >= HangarRules.MaxItems;
        foreach (var type in ItemCatalog.All)
        {
            var item = ItemCatalog.Get(type);
            AddRow(ShopList, $"{item.Name}\n{Effect(item, 0)}",
                Action($"Satın Al ({item.Price:N0})", HangarActionType.BuyItem, (int)type,
                    enabled: !full && state.Credits >= item.Price));
        }
    }

    private void FillAmmo(HangarState state)
    {
        Clear(AmmoList);
        foreach (var type in AmmoCatalog.All)
        {
            var ammo = AmmoCatalog.Get(type);
            if (ammo.IsUnlimited)
            {
                AddRow(AmmoList, $"{ammo.Name} (x{ammo.DamageMultiplier:0}): sınırsız, bedava");
                continue;
            }
            AddRow(AmmoList,
                $"{ammo.Name} (x{ammo.DamageMultiplier:0} hasar): {state.AmmoCount(type):N0} mermi\n" +
                $"Mermisi {ammo.PricePerRound} kredi; her atışta lazer başına bir mermi",
                Action("+100", HangarActionType.BuyAmmo, (int)type, 100,
                    enabled: state.Credits >= ammo.PricePerRound * 100),
                Action("+1000", HangarActionType.BuyAmmo, (int)type, 1000,
                    enabled: state.Credits >= ammo.PricePerRound * 1000));
        }
    }

    private Button UpgradeButton(HangarState state, OwnedItem item)
    {
        if (item.Level >= HangarRules.MaxLevel) return Disabled("En yüksek seviye");
        var cost = HangarRules.UpgradeCost(item);
        return Action($"Yükselt ({cost:N0})", HangarActionType.Upgrade, item.Id, enabled: state.Credits >= cost);
    }

    private void OnDevGrantPressed() => Hangar.Send(HangarActionType.DevGrantCredits, DevGrantCredits);

    private Button Action(string text, HangarActionType action, int arg, int count = 0, bool enabled = true)
    {
        var button = MakeButton(text);
        button.Disabled = !enabled;
        button.Pressed += () =>
        {
            MessageLabel.Text = "";
            Hangar.Send(action, arg, count);
        };
        return button;
    }

    private static Button Disabled(string text)
    {
        var button = MakeButton(text);
        button.Disabled = true;
        return button;
    }

    private static Button MakeButton(string text) =>
        new() { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 36) };

    private static void AddRow(VBoxContainer list, string text, params Button[] buttons)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label
        {
            Text = text,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center,
        });
        foreach (var button in buttons) row.AddChild(button);
        list.AddChild(row);
    }

    private static void Clear(Node list)
    {
        foreach (var child in list.GetChildren())
        {
            list.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static string Describe(OwnedItem item)
    {
        var stats = ItemCatalog.Get(item.Type);
        var level = item.Level > 0 ? $" +{item.Level}" : "";
        return $"{stats.Name}{level}: {Effect(stats, item.Level)}";
    }

    private static string Effect(ItemStats item, int level)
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
}
