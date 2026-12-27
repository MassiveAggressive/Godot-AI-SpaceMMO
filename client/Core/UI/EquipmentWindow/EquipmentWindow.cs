using Godot;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The equipment window (E), laid out like EVE's fitting window: on the left, in two tabs, the inventory (<see cref="InventoryView"/>) and the
/// named fittings (<see cref="FittingsPanel"/>; the side can be folded away; the player's choice is remembered), in the middle what is on the ship
/// (<see cref="EquipmentPane"/>), on the right what the ship is like with it (<see cref="ShipValues"/>). The ship is the one
/// chosen in the hangar (<see cref="HangarDesk.Ship"/>; it need not be flown), else the one flown. While a fitting is tried out
/// (<see cref="HangarDesk.Trial"/>) the catalog (<see cref="TrialCatalog"/>) stands in the inventory's place.
/// </summary>
[GlobalClass]
public partial class EquipmentWindow : HudWindow
{
    public const int ShipTab = EquipmentPane.ShipTab;
    public const int DronesTab = EquipmentPane.DronesTab;
    public const int PetTab = EquipmentPane.PetTab;

    private const float InventoryWidth = 232f;
    private const float ValuesWidth = 190f;
    private const string InventoryShown = "EquipmentWindowInventory";

    private HangarDesk _desk = null!;
    private readonly EquipmentPane _pane = new();
    private readonly InventoryView _inventory = new() { Compact = true };
    private readonly TrialCatalog _catalog = new();
    private readonly FittingsPanel _fittings = new();
    private Button _things = null!;
    private Button _kept = null!;
    private bool _showsKept;
    private bool _wasTrial;
    private Control _left = null!;
    private Button _fold = null!;
    private GridContainer _values = null!;

    public override void _Ready()
    {
        base._Ready();
        var row = UiKit.Row(6);
        Frame.GetNode<Control>("Body").AddChild(row);

        _left = UiKit.Row(8);
        var side = UiKit.Column(8);
        side.CustomMinimumSize = new Vector2(InventoryWidth, 0);
        side.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var tabs = UiKit.Row(2);
        _things = Tab("Envanter", false);
        _kept = Tab("Dizilimler", true);
        tabs.AddChild(_things);
        tabs.AddChild(_kept);
        side.AddChild(tabs);
        foreach (var content in new Control[] { _inventory, _catalog, _fittings }) side.AddChild(content);
        _left.AddChild(side);
        _left.AddChild(new VSeparator());
        row.AddChild(_left);
        _fold = UiKit.Button("", FoldInventory, 0);
        _fold.ThemeTypeVariation = UiStyle.MenuRow;
        _fold.CustomMinimumSize = new Vector2(16, 0);
        _fold.SizeFlagsVertical = SizeFlags.Fill;
        row.AddChild(_fold);

        _pane.CustomMinimumSize = new Vector2(300, 0);
        _pane.SizeFlagsStretchRatio = 1.6f;
        row.AddChild(_pane);
        row.AddChild(new VSeparator());

        var right = UiKit.Column(8);
        right.SizeFlagsHorizontal = SizeFlags.Fill;
        right.CustomMinimumSize = new Vector2(ValuesWidth, 0);
        right.AddChild(UiKit.Label("Değerler", 13, UiStyle.TextDim));
        _values = UiKit.StatGrid();
        right.AddChild(UiKit.Scroll(_values));
        row.AddChild(right);
        ShowInventory(ClientSettings.WindowOpen(InventoryShown, true));
    }

    private Button Tab(string text, bool kept)
    {
        var tab = UiKit.Button(text, () => ShowSide(kept));
        tab.ThemeTypeVariation = UiStyle.TabButton;
        tab.ToggleMode = true;
        return tab;
    }

    /// <summary>Shows a tab of the left side: the fittings, or the inventory (trying out: the catalog).</summary>
    private void ShowSide(bool kept)
    {
        var trial = _desk.Trial is not null;
        _showsKept = kept;
        _things.Text = trial ? "Katalog" : "Envanter";
        _things.SetPressedNoSignal(!kept);
        _kept.SetPressedNoSignal(kept);
        _fittings.Visible = kept;
        _inventory.Visible = !kept && !trial;
        _catalog.Visible = !kept && trial;
        if (_inventory.Visible) _inventory.Opened();
        if (_catalog.Visible) _catalog.Opened();
    }

    /// <summary>A trial opens the catalog, also from the fittings; its end leaves the tab.</summary>
    private void OnShipChanged()
    {
        var trial = _desk.Trial is not null;
        if (trial == _wasTrial) return;
        _wasTrial = trial;
        if (trial && !_left.Visible) ShowInventory(true);
        ShowSide(!trial && _showsKept);
    }

    /// <summary>Shows the named fittings (screenshot tests).</summary>
    public void ShowFittings() => ShowSide(true);

    public void Setup(HangarDesk desk)
    {
        _desk = desk;
        _inventory.Setup(desk);
        _catalog.Setup(desk);
        _fittings.Setup(desk);
        _pane.Setup(desk);
        desk.ShipChanged += OnShipChanged;
        ShowSide(false);
        _pane.Filled += FillValues;
    }

    /// <summary>Chooses the tab to show; the ship's own shows instead while the ship has no drones or no pet.</summary>
    public void ShowTab(int tab) => _pane.ShowTab(tab);

    protected override void OnOpened()
    {
        _pane.Opened();
        ShowSide(_showsKept);
    }

    private void FoldInventory()
    {
        ShowInventory(!_left.Visible);
        ClientSettings.SetWindowOpen(InventoryShown, _left.Visible);
        if (_left.Visible) ShowSide(_showsKept);
    }

    private void ShowInventory(bool shown)
    {
        _left.Visible = shown;
        _fold.Text = shown ? "◂" : "▸";
        _fold.TooltipText = shown ? "Envanteri ve dizilimleri gizle" : "Envanteri ve dizilimleri göster";
    }

    private void FillValues(HangarState state) => ShipValues.Fill(_values, state, _desk.Ship(state));
}
