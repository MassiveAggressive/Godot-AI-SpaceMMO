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
/// The middle of the <see cref="EquipmentWindow"/>: everything on one ship, in the tabs "Gemi", "Dronlar" and "Pet". The ship is the one chosen
/// in the hangar (<see cref="HangarDesk.Ship"/>; it need not be flown), else the one flown. The drones and pet tabs are
/// there only while the ship has drones or a pet; until then an empty place on the ship's tab takes the first one, and its
/// tab then opens.
/// <list type="bullet">
/// <item>Gemi: bars of the power and CPU in use: the weapons come online in the order they were fitted while the ship
/// feeds them, the rest are marked offline and do nothing (<see cref="Fitting"/>).</item>
/// <item>Under them the ship's weapon slots, and the ammunition it is filled up to at stations.</item>
/// <item>Dronlar: each drone put with the ship is a square with its own laser slots right beside it, and an empty square
/// takes the next one. Those drone control does not let fly are faint.</item>
/// <item>Pet: the pet's square with its laser slots and its module slots.</item>
/// </list>
/// The weapons, the drones and the pet are each a section that folds when its title is pressed.
/// Weak ships carry neither drones nor a pet and say so in a line. Things come from an <see cref="InventoryView"/> (the one
/// beside it, or a window of its own): dragged here they go where the tab shown is about while it has room (<see cref="HangarDesk.Aim"/>), else wherever there
/// is, or into the drone or pet they are let go on; dragged back they come off.
/// Under the tabs is the ship's hold, how full it is; what is let go on it goes there.
/// "Tümünü Çıkar" empties every slot of this ship, "Dene" starts trying things out from how it is fitted now: while a fitting is tried out
/// (<see cref="HangarDesk.Trial"/>) the pane shows and changes that ship, anywhere, and says so in amber.
/// </summary>
[GlobalClass]
public partial class EquipmentPane : CellPane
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
    private Button _tryButton = null!;
    private Control _trialNote = null!;
    private ProgressBar _powerBar = null!;
    private Label _powerText = null!;
    private ProgressBar _cpuBar = null!;
    private Label _cpuText = null!;
    private ProgressBar _holdBar = null!;
    private Label _holdText = null!;

    protected override string MoveText => "Çıkar";
    protected override HangarState? Shown => Desk.Trial?.State ?? Desk.State;
    protected override bool CanChange => Desk.Trial is not null || Desk.Docked;
    protected override bool IsTrial => Desk.Trial is not null;
    protected override string Hint => Desk.Trial is not null ? "Katalogdan buraya sürükle ya da çift bas; çift basınca çıkar." : ShownDocked ? "Eşyaları envanterden buraya sürükle; çift basınca çıkar." : HangarDesk.NotDocked;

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
        _tryButton = SmallButton("", OnTryPressed);
        _clearButton = SmallButton("Tümünü Çıkar", () => Command(() =>
        {
            if (Desk.Trial is not null) return Desk.Change(trial => trial.Clear());
            Desk.Send(HangarActionType.UnequipAll);
            return "";
        }));
        top.AddChild(_clearButton);
        top.AddChild(_tryButton);
        header.AddChild(top);
        var note = UiKit.Label("DENEME: hiçbir şey alınmaz, takılmaz ya da çıkarılmaz. Beğenirsen Dizilimler'den kaydet.", 12, UiStyle.Amber, wrap: true);
        note.CustomMinimumSize = new Vector2(280, 0); // (its height is right from the start)
        _trialNote = UiKit.Inset(note, 5);
        header.AddChild(_trialNote);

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

        var hold = UiKit.Row(8);
        hold.AddChild(UiKit.Label("Depo", 12, UiStyle.TextDim));
        (_holdBar, _holdText) = UiKit.TextBar(UiStyle.Good with { A = 0.6f }, 15, 11);
        _holdBar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _holdBar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _holdBar.TooltipText = "Geminin deposu: dolu / sığa. Yanında götürmek istediğini üstüne bırak.";
        hold.AddChild(_holdBar);
        header.AddChild(hold);
        foreach (var target in new Control[] { hold, _holdBar })
            target.SetDragForwarding(
                Callable.From((Vector2 _) => default(Variant)),
                Callable.From((Vector2 _, Variant data) => ItemCell.Dragged(data) is { Trial: false } drag && HoldPlace is { } to && Desk.CanCarry(drag.Keys, drag.From, to)),
                Callable.From((Vector2 _, Variant data) =>
                {
                    if (ItemCell.Dragged(data) is { } drag && HoldPlace is { } to) Command(() => Desk.Carry(drag.Keys, drag.From, to));
                }));
        _holdRow = hold;
        return header;
    }

    private Control _holdRow = null!;

    private Place? HoldPlace => Desk.State is { } state ? Place.InShip(Desk.Ship(state)) : null;

    protected override bool TakesDropsItself(Control control) => control == _holdRow;

    private void OnTryPressed()
    {
        if (Desk.Trial is not null) Desk.EndTrial();
        else if (Desk.State is { } state) Desk.Try(FittingTrial.Of(state, Desk.Ship(state)));
    }

    /// <summary>Loot fills the hold without the hangar's version changing.</summary>
    protected override bool IsStale(HangarState state)
    {
        ShowHold(state);
        if (state.FindShip(Desk.Ship(state)) is { } ship)
            foreach (var (type, label) in _refillHeld)
                if (IsInstanceValid(label)) label.Text = $"{ship.Hold.Count(type):N0} /";
        return false;
    }

    private void ShowHold(HangarState state)
    {
        var hold = Place.InShip(Desk.Ship(state));
        var (used, room) = (state.UsedAt(hold), state.CapacityOf(hold));
        UiKit.SetBar(_holdBar, used, room);
        _holdText.Text = $"{used:N0} / {room:N0}";
        _holdBar.Modulate = used >= room ? UiStyle.Bad : Colors.White;
    }

    /// <summary>Chooses the tab to show; the ship's own shows instead while the ship has no drones or no pet.</summary>
    public void ShowTab(int tab) => _tabs.CurrentTab = tab;

    public override void Opened()
    {
        _seen = null; // what changed while it was closed opens no tab
        Desk.Aim = () => IsVisibleInTree() ? Aim() : LoadoutRules.Anywhere;
        base.Opened();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!IsVisibleInTree()) return;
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
        PetTab when Shown is { } state && state.PetOf(Desk.Ship(state)) is { } pet => pet.Id,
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
        _trialNote.Visible = Desk.Trial is not null;
        _holdRow.Visible = Desk.Trial is null;
        _flown.Text = Desk.Trial is { } trial ? trial.From is { } from ? $"“{from.Name}” deneniyor" : "deneniyor" : ship == state.ActiveShip ? "uçtuğun gemi"
            : state.ShipHere(ship) ? "bu istasyonda bekliyor" : "başka bir istasyonda";
        FillButtons(state, ship, name);
        _refillHeld.Clear();
        ShowHold(state);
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
        var content = UiKit.Column(6);
        var slots = Flow();
        content.AddChild(slots);
        foreach (var item in weapons)
            Add(slots, ItemCell.Of(state, item.Id, true, LoadoutRules.ShipItself)).Offline = state.CanUse(item.Type) && !fitting.IsOnline(item);
        for (var i = weapons.Count; i < stats.WeaponSlots; i++)
            AddEmpty(slots, "Boş silah slotu (lazer, roketatar ya da maden aracı)", "Weapon", LoadoutRules.ShipItself);
        if (fitting.AnyOffline)
            content.AddChild(UiKit.Label("Kırmızı çerçeveli silahlar kapalı: geminin gücü ya da CPU'su onlara yetmiyor.", 12,
                UiStyle.TextDim, wrap: true));
        AddSection("Silahlar", $"{weapons.Count} / {stats.WeaponSlots}", content);
        if (Desk.Trial is null)
            AddSection("Cephane", state.FindShip(ship)?.Refill is { } own ? own.Count == 0 ? "doldurma kapalı" : "elle ayarlı" : "kendiliğinden", BuildRefill(state, ship));

        if (stats.DroneBays > 0 && !state.DronesOf(ship).Any()) FillDrones(state, ship, stats.DroneBays);
        if (stats.PetBay && state.PetOf(ship) is null) FillPet(state, ship);
        if (!stats.CarriesHelpers)
            Sections.AddChild(UiKit.Label("Bu gemi dron ve pet taşımaz; daha güçlü bir gemi gerekir.", 12, UiStyle.TextDim, wrap: true));
    }

    /// <summary>
    /// The ammunition this ship is filled up to at stations, a line for each: how much is in its hold and the amount to fill up to
    /// (0: none); "Kendiliğinden" goes back to what is selected (<see cref="AmmoRules.TargetsOf"/>). Works anywhere.
    /// </summary>
    private Control BuildRefill(HangarState state, ShipId ship)
    {
        var column = UiKit.Column(4);
        var owned = state.FindShip(ship)!;
        var targets = AmmoRules.TargetsOf(state, owned);
        var kept = state.StoreAt(Place.AtStation(state.Station));
        var types = AmmoCatalog.Lasers.Concat(AmmoCatalog.Rockets)
            .Where(type => targets.ContainsKey(type) || owned.Hold.Count(type) > 0 || kept?.Count(type) > 0).ToList();
        foreach (var type in types)
        {
            var row = UiKit.Row(8);
            row.AddChild(new TextureRect
            {
                Texture = UiStyle.Icon(AmmoCatalog.IsRocket(type) ? "Rocket" : "Ammo"), Modulate = UiStyle.AmmoColor(type), CustomMinimumSize = new Vector2(16, 16),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            });
            var name = UiKit.Label(AmmoCatalog.Get(type).Name, 13);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(name);
            var held = UiKit.Label($"{owned.Hold.Count(type):N0} /", 13, UiStyle.TextDim);
            held.TooltipText = "Gemide / istasyonda tamamlanacak miktar";
            held.MouseFilter = MouseFilterEnum.Pass;
            row.AddChild(held);
            _refillHeld[type] = held;
            var amount = new AmountPicker { Presets = AmmoCatalog.IsRocket(type) ? RocketTargets : RoundTargets, Min = 0, Max = HangarRules.MaxAmmo };
            amount.Value = targets.GetValueOrDefault(type);
            amount.AmountChanged += count => Desk.Send(HangarActionType.SetRefill, (int)type, count);
            row.AddChild(amount);
            column.AddChild(row);
        }
        var bottom = UiKit.Row(8);
        var hint = UiKit.Label("Gemi istasyona gelince oradaki cephanenden bu miktarlara tamamlanır.", 12, UiStyle.TextDim, wrap: true);
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bottom.AddChild(hint);
        if (owned.Refill is not null)
        {
            var automatic = SmallButton("Kendiliğinden", () => Desk.Send(HangarActionType.SetRefill, 0, 1));
            automatic.TooltipText = $"Seçili lazer cephanesinden {AmmoRules.DefaultRounds:N0}, roketatar varsa seçili roketten {AmmoRules.DefaultRockets:N0}.";
            bottom.AddChild(automatic);
        }
        column.AddChild(bottom);
        return column;
    }

    private static readonly int[] RoundTargets = [0, 1_000, 5_000, 10_000, 50_000];
    private static readonly int[] RocketTargets = [0, 100, 500, 1_000, 5_000];
    /// <summary>What is held of each ammunition, written again as it is fired.</summary>
    private readonly Dictionary<AmmoType, Label> _refillHeld = new();

    private void FillButtons(HangarState state, ShipId ship, string name)
    {
        var anyFitted = state.Items.Exists(item => item.IsTakenIn(ship)) || state.PetOf(ship) is { Fitted.Count: > 0 };
        _clearButton.Disabled = !ShownDocked || !anyFitted;
        _clearButton.TooltipText = !ShownDocked ? "Yalnızca üs istasyonunda."
            : $"{name} üstündeki bütün slotları boşaltır: gemi, dronlar, pet ve petin modülleri. Dronlar ve pet gemide kalır.";
        _tryButton.Text = Desk.Trial is null ? "Dene" : "Denemeyi Bitir";
        _tryButton.TooltipText = Desk.Trial is null
            ? "Almadan dener: istediğin gemiye mağazadaki her şeyi takıp değerlerine bakarsın. Her yerde çalışır, gerçek gemin değişmez."
            : "Gerçek gemine döner. Kaydetmediğin deneme kaybolur.";
    }

    /// <summary>Each drone with its slots in a frame of its own, side by side.</summary>
    private void FillDrones(HangarState state, ShipId ship, int bays)
    {
        var drones = state.DronesOf(ship).ToList();
        var flying = state.FlyingDronesOf(ship).Select(drone => drone.Id).ToHashSet();
        var buttons = new List<Button>();
        if (Desk.Trial is null && drones.Count < bays && state.Drones.Exists(drone => state.ShipWith(drone) is null && state.IsHere(drone)))
            buttons.Add(ChangeButton("Hepsini Ekle", "Envanterdeki dronları yer kaldıkça bu gemiye ekler (en çok slotlu olanlar önce).",
                () => Desk.Send(HangarActionType.SetShipDrone, 0, 1)));
        if (drones.Count > 0)
            buttons.Add(ChangeButton("Hepsini Kaldır", "Bu geminin dronları envantere döner, üstlerindeki lazerler de.",
                () =>
                {
                    if (Desk.Trial is not null) Desk.Change(trial => trial.RemoveDrones());
                    else Desk.Send(HangarActionType.SetShipDrone);
                }));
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
        var section = AddSection("Dronlar", $"{drones.Count} / {bays}{(flying.Count < drones.Count ? $" · {flying.Count} uçuyor" : "")}", groups);
        foreach (var button in buttons) section.AddTitleBarControl(button);
    }

    private void FillPet(HangarState state, ShipId ship)
    {
        var pet = state.PetOf(ship);
        var groups = Flow();
        AddSection("Pet", pet is null ? "" : $"seviye {state.PetLevel}", groups);
        var cells = AddGroup(groups);
        if (pet is null)
        {
            AddEmpty(cells, "Boş pet yeri: envanterden bir pet sürükle", "Pet", LoadoutRules.Anywhere);
            return;
        }
        Add(cells, ItemCell.Of(state, pet.Id, true, pet.Id));
        var lasers = state.ItemsOnPet(ship).ToList();
        foreach (var item in lasers) Add(cells, ItemCell.Of(state, item.Id, true, pet.Id));
        for (var i = lasers.Count; i < PetCatalog.LaserSlots(state.PetLevel); i++) AddEmpty(cells, "Petin boş lazer slotu", "Laser", pet.Id);
        var modules = AddGroup(groups);
        foreach (var module in pet.Fitted) Add(modules, ItemCell.Of(state, LoadoutRules.ModuleKey(module), true, pet.Id));
        for (var i = pet.Fitted.Count; i < PetCatalog.ModuleSlots(state.PetLevel); i++) AddEmpty(modules, "Boş pet modülü slotu", "Pet", pet.Id);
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

    protected override string Move(IReadOnlyCollection<int> keys) =>
        Desk.Trial is not null ? Desk.Change(trial => trial.TakeOff(keys)) : Desk.TakeOff(keys);

    protected override List<int> Movable(IReadOnlyList<int> keys) => keys.ToList();

    // From the inventory (or, trying out, from the catalog) anything (what does not go says why); from the window itself only to
    // another drone, the pet or the ship.
    protected override bool Takes(int place, CellDrag drag) => CanChange && drag.Trial == Desk.Trial is not null && Shown is { } state
        && (!drag.Fitted ? drag.Keys.Any(key => CanFit(state, key))
            : place != LoadoutRules.Anywhere && LoadoutRules.Plan(state, drag.Keys, place, Desk.Ship(state)).Count > 0);

    protected override string Drop(int place, CellDrag drag)
    {
        if (Shown is not { } state) return "";
        var keys = drag.Keys.Where(key => CanFit(state, key)).ToList();
        return Desk.Trial is null ? Desk.PutOn(keys, place) : Desk.TryOn(keys, place);
    }

    private static bool CanFit(HangarState state, int key) => !ItemCell.IsSupply(key) && state.FindBlueprint(key) is null;
}
