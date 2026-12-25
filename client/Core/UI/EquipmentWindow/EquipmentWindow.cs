using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The equipment window (E): everything on one ship, in the tabs "Gemi", "Dronlar" and "Pet". The ship is the one chosen
/// in the hangar (<see cref="HangarDesk.Ship"/>; it need not be flown), else the one flown. The drones and pet tabs are
/// there only while the ship has drones or a pet; until then an empty place on the ship's tab takes the first one, and its
/// tab then opens.
/// <list type="bullet">
/// <item>Gemi: bars of the power and CPU in use: the weapons come online in the order they were fitted while the ship
/// feeds them, the rest are marked offline and do nothing (<see cref="Fitting"/>).</item>
/// <item>Under them the ship's weapon slots.</item>
/// <item>Dronlar: each drone put with the ship is a square with its own laser slots right beside it, and an empty square
/// takes the next one. Those drone control does not let fly are faint.</item>
/// <item>Pet: the pet's square with its laser slots and its module slots.</item>
/// </list>
/// Weak ships carry neither drones nor a pet and say so in a line. Things come from the <see cref="InventoryWindow"/>:
/// dragged here they go where the tab shown is about while it has room (<see cref="HangarDesk.Aim"/>), else wherever there
/// is, or into the drone or pet they are let go on; dragged back they come off.
/// "Tümünü Çıkar" empties every slot of this ship, "Kaydet" keeps where every item is and "Geri Yükle" puts them back.
/// </summary>
[GlobalClass]
public partial class EquipmentWindow : CellWindow
{
    public const int ShipTab = 0;
    public const int DronesTab = 1;
    public const int PetTab = 2;

    /// <summary>Something dragged opens the tab it is held over after this long (s).</summary>
    private const double HoverSeconds = 0.35;

    private TabBar _tabs = null!;
    private int _hoverTab = -1;
    private double _hoverTime;
    private Control _bars = null!;
    private bool _placingTabs; // the tab changes while the window is being filled: not to fill it again
    /// <summary>The ship last shown and what it had: its first drone or its pet, just put with it, opens its tab.</summary>
    private (ShipId Ship, bool Drones, bool Pet)? _seen;
    private Label _ship = null!;
    private Label _flown = null!;
    private Button _clearButton = null!;
    private Button _saveButton = null!;
    private Button _restoreButton = null!;
    private ProgressBar _powerBar = null!;
    private Label _powerText = null!;
    private ProgressBar _cpuBar = null!;
    private Label _cpuText = null!;

    protected override string MoveText => "Çıkar";
    protected override string Hint => "Eşyaları envanterden buraya sürükle; çift basınca çıkar.";

    protected override Control BuildHeader()
    {
        var header = UiKit.Column(8);
        var top = UiKit.Row(8);
        _ship = UiKit.Label("", 16, UiStyle.Heading);
        top.AddChild(_ship);
        _flown = UiKit.Label("", 12, UiStyle.TextDim);
        _flown.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _flown.ClipText = true;
        top.AddChild(_flown);
        _saveButton = SmallButton("Kaydet", () => Desk.Send(HangarActionType.SaveLayout));
        _saveButton.TooltipText = "Her eşyanın nerede takılı olduğunu (bütün gemiler, dronları ve petleri) kaydeder.";
        _restoreButton = SmallButton("Geri Yükle", () => Desk.Send(HangarActionType.RestoreLayout));
        _clearButton = SmallButton("Tümünü Çıkar", () => Desk.Send(HangarActionType.UnequipAll));
        top.AddChild(_saveButton);
        top.AddChild(_restoreButton);
        top.AddChild(_clearButton);
        header.AddChild(top);

        _tabs = new TabBar { FocusMode = FocusModeEnum.None, ClipTabs = false, SwitchOnDragHover = false };
        foreach (var tab in new[] { "Gemi", "Dronlar", "Pet" }) _tabs.AddTab(tab);
        _tabs.TabChanged += _ =>
        {
            if (!_placingTabs) Refresh();
        };
        header.AddChild(_tabs);

        var bars = UiKit.Row(8);
        _bars = bars;
        (_powerBar, _powerText) = UiKit.TextBar(UiStyle.Amber with { A = 0.6f }, 15, 11);
        (_cpuBar, _cpuText) = UiKit.TextBar(UiStyle.Accent with { A = 0.6f }, 15, 11);
        foreach (var (name, bar) in new[] { ("Güç", _powerBar), ("CPU", _cpuBar) })
        {
            bars.AddChild(UiKit.Label(name, 12, UiStyle.TextDim));
            bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            bar.TooltipText = "Çalışan silahların kullandığı / geminin verdiği. Silahlar takılma sırasıyla açılır; güç ya da CPU " +
                              "yetmeyince kalanlar kapalı durur. Dronlar ve pet kendi gücüyle çalışır.";
            bars.AddChild(bar);
        }
        header.AddChild(bars);
        return header;
    }

    /// <summary>Chooses the tab to show; the ship's own shows instead while the ship has no drones or no pet.</summary>
    public void ShowTab(int tab) => _tabs.CurrentTab = tab;

    protected override void OnOpened()
    {
        _seen = null; // what changed while it was closed opens no tab
        Desk.Aim = () => Visible ? Aim() : LoadoutRules.Anywhere;
        base.OnOpened();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!Visible) return;
        // Held over a tab: it opens, so things can be moved between the ship, its drones and its pet.
        var over = GetViewport().GuiIsDragging() && _tabs.GetGlobalRect().HasPoint(Pointer)
            ? _tabs.GetTabIdxAtPoint(Pointer - _tabs.GlobalPosition) : -1;
        _hoverTime = over == _hoverTab ? _hoverTime + delta : 0;
        _hoverTab = over;
        if (over >= 0 && over != _tabs.CurrentTab && _hoverTime >= HoverSeconds) ShowTab(over);
    }

    /// <summary>Where things put on the ship go first: what the tab shown is about.</summary>
    private int Aim() => _tabs.CurrentTab switch
    {
        DronesTab => LoadoutRules.Drones,
        PetTab when Desk.State is { } state && state.PetOf(Desk.Ship(state)) is { } pet => pet.Id,
        _ => LoadoutRules.Anywhere, // the ship itself comes first
    };

    /// <summary>
    /// The drones and pet tabs are there only while the ship has drones or a pet; a tab that goes away while shown gives
    /// way to the ship's own.
    /// </summary>
    private void PlaceTabs(HangarState state, ShipId ship)
    {
        var drones = state.DronesOf(ship).Count();
        var pet = state.PetOf(ship) is not null;
        var shown = _tabs.CurrentTab;
        if (_seen is { } seen && seen.Ship == ship)
        {
            if (drones > 0 && !seen.Drones) shown = DronesTab;
            else if (pet && !seen.Pet) shown = PetTab;
        }
        if ((shown == DronesTab && drones == 0) || (shown == PetTab && !pet)) shown = ShipTab;
        _seen = (ship, drones > 0, pet);

        _placingTabs = true;
        _tabs.SetTabTitle(DronesTab, $"Dronlar ({state.FlyingDronesOf(ship).Count()}/{drones} uçuyor)");
        _tabs.SetTabTitle(PetTab, $"Pet (Seviye {state.PetLevel})");
        _tabs.SetTabHidden(DronesTab, drones == 0);
        _tabs.SetTabHidden(PetTab, !pet);
        _tabs.CurrentTab = shown;
        _placingTabs = false;
    }

    protected override void Fill(HangarState state)
    {
        var ship = Desk.Ship(state);
        var stats = ShipCatalog.Get(state.TypeOf(ship));
        var name = state.ShipName(ship);
        _ship.Text = name;
        _flown.Text = ship == state.ActiveShip ? "uçtuğun gemi" : "hangarda bekliyor";
        FillButtons(state, ship, name);
        PlaceTabs(state, ship);
        _bars.Visible = _tabs.CurrentTab == ShipTab;
        if (_tabs.CurrentTab == DronesTab) FillDrones(state, ship, stats.DroneBays);
        else if (_tabs.CurrentTab == PetTab) FillPet(state, ship);
        else FillShip(state, ship, stats);
    }

    /// <summary>The ship's own slots, and the places of the first drone and the pet while it has none.</summary>
    private void FillShip(HangarState state, ShipId ship, ShipStats stats)
    {
        // In the order they were fitted: the first come online first.
        var weapons = Fitting.Fitted(state, ship);
        var fitting = Fitting.Of(state, ship);
        ShowFitting(fitting);
        AddSection("Silahlar", $"{weapons.Count} / {stats.WeaponSlots}");
        var slots = Flow();
        foreach (var item in weapons)
            Add(slots, ItemCell.Of(state, item.Id, true, LoadoutRules.ShipItself)).Offline = state.CanUse(item.Type) && !fitting.IsOnline(item);
        for (var i = weapons.Count; i < stats.WeaponSlots; i++)
            AddEmpty(slots, "Boş silah slotu (lazer, roketatar ya da maden aracı)", "Weapon", LoadoutRules.ShipItself);
        Sections.AddChild(slots);
        if (fitting.AnyOffline)
            Sections.AddChild(UiKit.Label("Kırmızı çerçeveli silahlar kapalı: geminin gücü ya da CPU'su onlara yetmiyor.", 12,
                UiStyle.TextDim, wrap: true));

        AddSampleGenerators();

        if (stats.DroneBays > 0 && !state.DronesOf(ship).Any()) FillDrones(state, ship, stats.DroneBays);
        if (stats.PetBay && state.PetOf(ship) is null) FillPet(state, ship);
        if (!stats.CarriesHelpers)
            Sections.AddChild(UiKit.Label("Bu gemi dron ve pet taşımaz; daha güçlü bir gemi gerekir.", 12, UiStyle.TextDim, wrap: true));
    }

    /// <summary>TEST (docs/TEST-NOTLARI.md): a second kind of slot under the weapons, only to see how it looks. To be removed.</summary>
    private void AddSampleGenerators()
    {
        AddSection("Jeneratörler", "3 / 5");
        var slots = Flow();
        Add(slots, ItemCell.Sample("Shield", new Color(0.4f, 0.7f, 1f), "KJ-2", LoadoutRules.ShipItself));
        Add(slots, ItemCell.Sample("Shield", new Color(0.4f, 0.7f, 1f), "KJ-2", LoadoutRules.ShipItself));
        Add(slots, ItemCell.Sample("Engine", new Color(0.55f, 1f, 0.65f), "HJ-1", LoadoutRules.ShipItself));
        for (var i = 3; i < 5; i++) AddEmpty(slots, "Boş jeneratör slotu (test)", "Power", LoadoutRules.ShipItself);
        Sections.AddChild(slots);
    }

    private void FillButtons(HangarState state, ShipId ship, string name)
    {
        var anyFitted = state.Items.Exists(item => item.IsTakenIn(ship)) || state.PetOf(ship) is { Fitted.Count: > 0 };
        _clearButton.Disabled = !ShownDocked || !anyFitted;
        _clearButton.TooltipText = !ShownDocked ? "Yalnızca üs istasyonunda."
            : $"{name} üstündeki bütün slotları boşaltır: gemi, dronlar, pet ve petin modülleri. Dronlar ve pet gemide kalır.";
        _restoreButton.Disabled = !ShownDocked || state.SavedLayout is null;
        _restoreButton.TooltipText = !ShownDocked ? "Yalnızca üs istasyonunda."
            : state.SavedLayout is null ? "Henüz kayıt yok; önce Kaydet'e bas."
            : "Eşyaları kaydedilen yerlerine geri takar (bütün gemiler, dronları ve petleri).";
    }

    /// <summary>Each drone with its slots in a frame of its own, side by side.</summary>
    private void FillDrones(HangarState state, ShipId ship, int bays)
    {
        var drones = state.DronesOf(ship).ToList();
        var flying = state.FlyingDronesOf(ship).Select(drone => drone.Id).ToHashSet();
        var buttons = new List<Button>();
        if (drones.Count < bays && state.Drones.Count > drones.Count)
            buttons.Add(ChangeButton("Hepsini Ekle", "Envanterdeki dronları yer kaldıkça bu gemiye ekler (en çok slotlu olanlar önce).",
                () => Desk.Send(HangarActionType.SetShipDrone, 0, 1)));
        if (drones.Count > 0)
            buttons.Add(ChangeButton("Hepsini Kaldır", "Bu geminin dronları envantere döner, üstlerindeki lazerler de.",
                () => Desk.Send(HangarActionType.SetShipDrone)));
        AddSection("Dronlar", $"{drones.Count} / {bays}{(flying.Count < drones.Count ? $" · {flying.Count} uçuyor" : "")}", buttons);
        var groups = Flow();
        foreach (var drone in drones)
        {
            var cells = AddGroup(groups);
            Add(cells, ItemCell.Of(state, drone.Id, true, drone.Id)).Idle = !flying.Contains(drone.Id);
            var lasers = state.ItemsOnDrone(drone.Id, ship).ToList();
            foreach (var item in lasers)
                Add(cells, ItemCell.Of(state, item.Id, true, drone.Id)).Idle = !flying.Contains(drone.Id);
            for (var i = lasers.Count; i < DroneCatalog.Get(drone.Type).Slots; i++)
                AddEmpty(cells, "Dronun boş lazer slotu", "Laser", drone.Id);
        }
        if (drones.Count < bays) AddEmpty(AddGroup(groups), "Boş dron yeri: envanterden bir dron sürükle", "Drone", LoadoutRules.Anywhere);
        Sections.AddChild(groups);
    }

    private void FillPet(HangarState state, ShipId ship)
    {
        var pet = state.PetOf(ship);
        AddSection("Pet", pet is null ? "" : $"seviye {state.PetLevel}");
        var groups = Flow();
        var cells = AddGroup(groups);
        if (pet is null)
        {
            AddEmpty(cells, "Boş pet yeri: envanterden bir pet sürükle", "Pet", LoadoutRules.Anywhere);
            Sections.AddChild(groups);
            return;
        }
        Add(cells, ItemCell.Of(state, pet.Id, true, pet.Id));
        var lasers = state.ItemsOnPet(ship).ToList();
        foreach (var item in lasers) Add(cells, ItemCell.Of(state, item.Id, true, pet.Id));
        for (var i = lasers.Count; i < PetCatalog.LaserSlots(state.PetLevel); i++) AddEmpty(cells, "Petin boş lazer slotu", "Laser", pet.Id);
        var modules = AddGroup(groups);
        foreach (var module in pet.Fitted) Add(modules, ItemCell.Of(state, LoadoutRules.ModuleKey(module), true, pet.Id));
        for (var i = pet.Fitted.Count; i < PetCatalog.ModuleSlots(state.PetLevel); i++) AddEmpty(modules, "Boş pet modülü slotu", "Pet", pet.Id);
        Sections.AddChild(groups);
    }

    /// <summary>A section's title, how much of it is used, and its buttons on the right.</summary>
    private void AddSection(string title, string used, IEnumerable<Button>? buttons = null)
    {
        var row = UiKit.Row(8);
        row.CustomMinimumSize = new Vector2(0, 24);
        row.AddChild(UiKit.Label(title, 13, UiStyle.Text));
        var count = UiKit.Label(used, 12, UiStyle.TextDim);
        count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(count);
        foreach (var button in buttons ?? []) row.AddChild(button);
        Sections.AddChild(row);
    }

    /// <summary>Squares that belong together, on a shade of their own.</summary>
    private static HBoxContainer AddGroup(Container groups)
    {
        var row = UiKit.Row(2);
        groups.AddChild(UiKit.Inset(row, 3));
        return row;
    }

    private void AddEmpty(Container grid, string tooltip, string icon, int place)
    {
        var cell = ItemCell.Empty(tooltip, true, place);
        cell.SetHint(icon);
        Add(grid, cell);
    }

    /// <summary>Fills the power and CPU bars; while a weapon is offline they also say what all fitted ones would need.</summary>
    private void ShowFitting(FittingState fitting)
    {
        UiKit.SetBar(_powerBar, fitting.PowerUsed, fitting.Power);
        UiKit.SetBar(_cpuBar, fitting.CpuUsed, fitting.Cpu);
        _powerText.Text = Text(fitting.PowerUsed, fitting.Power, fitting.PowerFitted);
        _cpuText.Text = Text(fitting.CpuUsed, fitting.Cpu, fitting.CpuFitted);

        static string Text(int used, int has, int needed) =>
            needed > used ? $"{used:N0} / {has:N0}  (hepsi {needed:N0})" : $"{used:N0} / {has:N0}";
    }

    protected override string Move(IReadOnlyCollection<int> keys) => Desk.TakeOff(keys);

    protected override List<int> Movable(IReadOnlyList<int> keys) => keys.ToList();

    // From the inventory anything (what does not go says why); from the window itself only to another drone, the pet or
    // the ship.
    protected override bool Takes(int place, IReadOnlyList<int> keys, bool fitted) =>
        !fitted || (place != LoadoutRules.Anywhere && Desk.Fits(keys, place).Count > 0);

    protected override string Drop(int place, IReadOnlyList<int> keys, bool fitted) => Desk.PutOn(keys, place);
}
