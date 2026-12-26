using Godot;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The equipment window (E), laid out like EVE's fitting window: on the left the inventory (<see cref="InventoryView"/>, which
/// can be folded away; the player's choice is remembered), in the middle what is on the ship
/// (<see cref="EquipmentPane"/>), on the right what the ship is like with it (<see cref="ShipValues"/>). The ship is the one
/// chosen in the hangar (<see cref="HangarDesk.Ship"/>; it need not be flown), else the one flown.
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
    private Control _left = null!;
    private Button _fold = null!;
    private GridContainer _values = null!;

    public override void _Ready()
    {
        base._Ready();
        var row = UiKit.Row(10);
        Frame.GetNode<Control>("Body").AddChild(row);

        _left = UiKit.Row(10);
        _inventory.CustomMinimumSize = new Vector2(InventoryWidth, 0);
        _left.AddChild(_inventory);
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

    public void Setup(HangarDesk desk)
    {
        _desk = desk;
        _inventory.Setup(desk);
        _pane.Setup(desk);
        _pane.Filled += FillValues;
    }

    /// <summary>Chooses the tab to show; the ship's own shows instead while the ship has no drones or no pet.</summary>
    public void ShowTab(int tab) => _pane.ShowTab(tab);

    protected override void OnOpened()
    {
        _pane.Opened();
        _inventory.Opened();
    }

    private void FoldInventory()
    {
        ShowInventory(!_left.Visible);
        ClientSettings.SetWindowOpen(InventoryShown, _left.Visible);
        if (_left.Visible) _inventory.Opened();
    }

    private void ShowInventory(bool shown)
    {
        _left.Visible = shown;
        _fold.Text = shown ? "◂" : "▸";
        _fold.TooltipText = shown ? "Envanteri gizle" : "Envanteri göster";
    }

    private void FillValues(HangarState state) => ShipValues.Fill(_values, state, _desk.Ship(state));
}
