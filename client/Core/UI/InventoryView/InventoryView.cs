using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The inventory, like EVE's: the places in reach (this station, the hold of the ship flown, its pet's, and those of the ships
/// parked here; <see cref="HangarState.IsHere(Place)"/>) and what is kept in the one chosen, in foldable sections by kind,
/// strongest first, with a search, a filter, how full it is and what it is worth. Things are dragged onto a ship
/// (<see cref="EquipmentPane"/>), onto another place or into another inventory window; the button (or a double press on what
/// cannot be fitted) carries them to the place across: from the station into the ship's hold and back, in space between the
/// ship and its pet. For one stack picked an amount can be set. At a station materials are sold from here. Ammunition in the hold is what the ship fires.
/// <para><see cref="Compact"/> (inside the equipment window): the places are a list to open instead of a column.</para>
/// </summary>
[GlobalClass]
public partial class InventoryView : CellPane
{
    private const float PlacesWidth = 168f;
    private static readonly ItemCategory[] Categories =
        [ItemCategory.Laser, ItemCategory.RocketLauncher, ItemCategory.MiningLaser, ItemCategory.CrystalCutter];
    private static readonly string[] Filters = ["Hepsi", "Silahlar", "Dronlar ve pet", "Cephane", "Hammaddeler"];
    private const int Weapons = 1;
    private const int Helpers = 2;
    private const int Ammunition = 3;
    private const int Materials = 4;

    /// <summary>A place on the list: its name, its icon and whether it belongs to the one above it.</summary>
    private readonly record struct Entry(Place Place, string Name, string Icon, bool Under);

    public bool Compact { get; init; }

    /// <summary>A place was pressed with Shift: open it in a window of its own.</summary>
    public event Action<Place>? WindowRequested;

    /// <summary>The place the player chose; null: the station while at one, else the ship's hold.</summary>
    private Place? _chosen;
    private Place _shown;
    private List<Entry> _places = [];
    private VBoxContainer _placeRows = null!;
    private OptionButton _placeList = null!;
    private Label _title = null!;
    private ProgressBar _room = null!;
    private Label _roomText = null!;
    private LineEdit _search = null!;
    private OptionButton _filter = null!;
    private Label _worth = null!;
    private Button _sellAll = null!;
    private Button _carry = null!;
    private Button _sellPicked = null!;
    private AmountPicker _amount = null!;
    private int _amountFor;
    private string _shownGoods = "";

    protected override string MoveText => "Tak";
    protected override string Hint => ShownDocked ? "Gemiye takmak için ekipmana sürükle ya da çift bas."
        : "Taşımak için başka bir yere sürükle ya da çift bas.";
    protected override bool CanDrag => true;
    protected override Place From => _shown;

    public override void _Ready()
    {
        base._Ready();
        Sections.Resized += FitCells;
        if (Compact) return;
        // The places stand beside everything else: the pane's own children move into a column on the right.
        var children = GetChildren().OfType<Control>().Where(child => !child.TopLevel).ToList();
        var row = UiKit.Row(10);
        row.SizeFlagsVertical = SizeFlags.ExpandFill;
        _placeRows = UiKit.Column(2);
        var places = UiKit.Scroll(_placeRows);
        places.SizeFlagsHorizontal = SizeFlags.Fill;
        places.CustomMinimumSize = new Vector2(PlacesWidth, 0);
        row.AddChild(places);
        row.AddChild(new VSeparator());
        var column = UiKit.Column(8);
        column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (var child in children)
        {
            RemoveChild(child);
            column.AddChild(child);
        }
        row.AddChild(column);
        AddChild(row);
        MoveChild(row, 0);
    }

    /// <summary>Shows a place (as long as it is in reach).</summary>
    public void Show(Place place)
    {
        _chosen = place;
        Refresh();
    }

    protected override Control BuildHeader()
    {
        var header = UiKit.Column(6);
        _placeList = new OptionButton { FocusMode = FocusModeEnum.None, ClipText = true, Visible = Compact };
        _placeList.ItemSelected += index => Show(_places[(int)index].Place);
        header.AddChild(_placeList);

        var top = UiKit.Row(8);
        _title = UiKit.Label("", 15, UiStyle.Heading);
        _title.ClipText = true;
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.Visible = !Compact;
        top.AddChild(_title);
        _worth = UiKit.Label("", 12, UiStyle.Amber);
        _worth.TooltipText = "Tahmini değeri: eşya ve cephane mağaza fiyatından, hammaddeler istasyonların ödediğinden.";
        _worth.MouseFilter = MouseFilterEnum.Pass;
        top.AddChild(_worth);
        header.AddChild(top);

        (_room, _roomText) = UiKit.TextBar(UiStyle.Good with { A = 0.6f }, 15, 11);
        _room.TooltipText = "Dolu / sığa";
        header.AddChild(_room);

        var find = UiKit.Row(6);
        _search = new LineEdit { PlaceholderText = "Ara", ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _search.AddThemeFontSizeOverride("font_size", 13);
        _search.TextChanged += _ => Refresh();
        _search.TextSubmitted += _ => _search.ReleaseFocus();
        find.AddChild(_search);
        _filter = new OptionButton { FocusMode = FocusModeEnum.None };
        _filter.AddThemeFontSizeOverride("font_size", 13);
        foreach (var filter in Filters) _filter.AddItem(filter);
        _filter.ItemSelected += _ => Refresh();
        find.AddChild(_filter);
        header.AddChild(find);

        _sellAll = UiKit.Button("", OnSellAll, 26);
        _sellAll.ClipText = true;
        header.AddChild(_sellAll);
        return header;
    }

    protected override void BuildButtons(HBoxContainer row)
    {
        _amount = new AmountPicker { Presets = AmountPicker.SellAmounts, UpToMax = true };
        _amount.AmountChanged += _ => ShowCarry();
        row.AddChild(_amount);
        row.MoveChild(_amount, 1); // after the name
        _carry = SmallButton("", () => Command(() => Desk.Carry(Picked, _shown, Across()!.Value, Units())));
        row.AddChild(_carry);
        _sellPicked = SmallButton("Sat", () => Desk.SellMaterials(Desk.SellableMaterials(Picked), _shown, Units()));
        row.AddChild(_sellPicked);
    }

    // ---- The places ----

    protected override bool TakesDropsItself(Control control) => control == _placeRows;

    private static List<Entry> PlacesIn(HangarState state)
    {
        var places = new List<Entry>();
        if (state.Station != 0) places.Add(new Entry(Place.AtStation(state.Station), $"{MapCatalog.Get(state.Station).Name} istasyonu", "Hangar", false));
        foreach (var ship in state.Ships.Where(ship => state.ShipHere(ship.Id)).OrderBy(ship => ship.Id != state.ActiveShip))
        {
            places.Add(new Entry(Place.InShip(ship.Id), $"{state.ShipName(ship.Id)} deposu", "Ship", false));
            if (state.PetOf(ship.Id) is { } pet) places.Add(new Entry(Place.InPet(pet.Id), "Pet deposu", "Pet", true));
        }
        // A pet on no ship may still carry something.
        places.AddRange(state.Pets.Where(pet => state.ShipWith(pet) is null && state.IsHere(pet) && pet.Materials.Count > 0)
            .Select(pet => new Entry(Place.InPet(pet.Id), "Boştaki petin deposu", "Pet", false)));
        return places;
    }

    private void FillPlaces(HangarState state)
    {
        _places = PlacesIn(state);
        if (_chosen is { } chosen && _places.Exists(entry => entry.Place == chosen)) _shown = chosen;
        else _shown = _places[0].Place;
        var current = _places.Find(entry => entry.Place == _shown);
        _title.Text = current.Name;
        if (Compact)
        {
            _placeList.Clear();
            foreach (var entry in _places) _placeList.AddItem(entry.Name);
            _placeList.Select(_places.IndexOf(current));
            return;
        }
        UiKit.Clear(_placeRows);
        foreach (var entry in _places)
        {
            var place = entry.Place;
            var row = new Button
            {
                Text = entry.Name, Icon = UiStyle.Icon(entry.Icon), ExpandIcon = true, Alignment = HorizontalAlignment.Left, ClipText = true,
                ThemeTypeVariation = UiStyle.RowButton, ToggleMode = true, ButtonPressed = place == _shown, FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, 28), MouseDefaultCursorShape = CursorShape.PointingHand,
                TooltipText = $"{entry.Name}\n{RoomText(state, place)}\nShift ile basınca ayrı pencerede açılır.",
            };
            row.AddThemeConstantOverride("icon_max_width", 16);
            row.AddThemeFontSizeOverride("font_size", 13);
            row.Pressed += () =>
            {
                if (Input.IsKeyPressed(Key.Shift)) WindowRequested?.Invoke(place);
                else _chosen = place;
                CallDeferred(MethodName.RefreshPlaces);
            };
            // What is let go on a place goes there.
            row.SetDragForwarding(
                Callable.From((Vector2 _) => default(Variant)),
                Callable.From((Vector2 _, Variant data) => ItemCell.Dragged(data) is { } drag && Desk.CanCarry(drag.Keys, drag.From, place)),
                Callable.From((Vector2 _, Variant data) =>
                {
                    if (ItemCell.Dragged(data) is { } drag) Command(() => Desk.Carry(drag.Keys, drag.From, place));
                }));
            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", entry.Under ? 14 : 0);
            margin.AddChild(row);
            _placeRows.AddChild(margin);
        }
    }

    private void RefreshPlaces() => Refresh();

    private static string RoomText(HangarState state, Place place) => place.Kind == PlaceKind.Station
        ? "Sınırsız"
        : $"{state.UsedAt(place):N0} / {state.CapacityOf(place):N0}";

    /// <summary>Where the button carries what is picked: the ship's hold from anywhere else, from there the station, in space the pet.</summary>
    private Place? Across()
    {
        if (Desk.State is not { } state) return null;
        var hold = Place.InShip(state.ActiveShip);
        if (_shown.Kind == PlaceKind.Ship && _shown != hold) return Place.AtStation(state.Station);
        if (_shown != hold) return hold;
        if (state.Station != 0) return Place.AtStation(state.Station);
        return state.ActivePet is { } pet ? Place.InPet(pet.Id) : null;
    }

    // ---- What is in it ----

    /// <summary>
    /// Collected materials, or an ammunition used up or new here, build it again; rounds being fired only change their number, which
    /// is written into the cell there is (building takes milliseconds, and a ship fires several times a second).
    /// </summary>
    protected override bool IsStale(HangarState state)
    {
        if (GoodsIn(state) != _shownGoods) return true;
        if (state.StoreAt(_shown) is not { Ammo.Count: > 0 } store) return false;
        foreach (var cell in CellsIn(Sections))
            if (ItemCell.AmmoOf(cell.Key) is { } type && cell.Count != store.Count(type))
            {
                cell.Count = store.Count(type);
                cell.QueueRedraw();
            }
        ShowRoom(state);
        return false;
    }

    private string GoodsIn(HangarState state) =>
        $"{string.Join(",", state.MaterialsAt(_shown) ?? [])};{string.Join(",", state.StoreAt(_shown)?.Ammo.Keys.Order() ?? Enumerable.Empty<AmmoType>())}";

    protected override void Fill(HangarState state)
    {
        FillPlaces(state);
        _shownGoods = GoodsIn(state);
        var here = _shown;
        var free = state.Items.Where(item => item.IsStored && item.At == here && Named(ItemCatalog.Get(item.Type).Name)).ToList();
        foreach (var category in Categories)
            AddCells(CategoryName(category), Weapons, Strongest(free.Where(item => ItemCatalog.Get(item.Type).Category == category))
                .Select(item => ItemCell.Of(state, item.Id, false)));
        AddCells("Dronlar", Helpers, state.Drones.Where(drone => drone.At == here && state.ShipWith(drone) is null && Named(DroneCatalog.Get(drone.Type).Name))
            .OrderByDescending(drone => DroneCatalog.Get(drone.Type).Slots).Select(drone => ItemCell.Of(state, drone.Id, false)));
        AddCells("Petler", Helpers, state.Pets.Where(pet => pet.At == here && state.ShipWith(pet) is null && Named(PetCatalog.Name))
            .Select(pet => ItemCell.Of(state, pet.Id, false)));
        AddCells("Pet modülleri", Helpers, PetCatalog.Modules.Where(module => state.StoreAt(here)?.Count(module) > 0 && Named(PetCatalog.ModuleName(module)))
            .Select(module => Stack(state, LoadoutRules.ModuleKey(module), state.StoreAt(here)!.Count(module))));
        AddCells("Cephane", Ammunition, AmmoCatalog.Lasers.Concat(AmmoCatalog.Rockets)
            .Where(type => state.StoreAt(here)?.Count(type) > 0 && Named(AmmoCatalog.Get(type).Name))
            .Select(type => Stack(state, ItemCell.AmmoKey(type), state.StoreAt(here)!.Count(type))));
        var materials = state.MaterialsAt(here) ?? [];
        AddCells("Hammaddeler", Materials, MaterialCatalog.All.Where(type => materials.GetValueOrDefault(type) > 0 && Named(MaterialCatalog.Get(type).Name))
            .Select(type => Stack(state, ItemCell.MaterialKey(type), materials[type])));

        if (Sections.GetChildCount() == 0)
            Sections.AddChild(UiKit.Label(_search.Text.Length > 0 || _filter.Selected > 0 ? "Aradığın burada yok."
                : here.Kind == PlaceKind.Station ? "Bu istasyonda eşyan yok. Mağazadan aldıkların buraya gelir (B)." : "Boş.", 12, UiStyle.TextDim, wrap: true));

        _room.Visible = here.Kind != PlaceKind.Station;
        ShowRoom(state);
        FillSale(state, materials);
        FitCells();
    }

    /// <summary>What the place shown is worth and how full it is.</summary>
    private void ShowRoom(HangarState state)
    {
        _worth.Text = UiKit.Money(Worth.In(state, _shown));
        var (used, room) = (state.UsedAt(_shown), state.CapacityOf(_shown));
        UiKit.SetBar(_room, used, room);
        _roomText.Text = RoomText(state, _shown);
        _room.Modulate = used >= room ? UiStyle.Bad : Colors.White;
    }

    private bool Named(string name) => name.Contains(_search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private static ItemCell Stack(HangarState state, int key, int count)
    {
        var cell = ItemCell.Of(state, key, false);
        cell.Count = count;
        return cell;
    }

    private void AddCells(string title, int filter, IEnumerable<ItemCell> cells)
    {
        if (_filter.Selected > 0 && _filter.Selected != filter) return;
        var grid = Flow();
        foreach (var cell in cells) Add(grid, cell);
        if (grid.GetChildCount() == 0)
        {
            grid.Free();
            return;
        }
        AddSection(title, filter is Materials or Ammunition ? "" : $"{CellsIn(grid).Sum(cell => cell.Count)}", grid);
    }

    /// <summary>The squares grow a little so that a full row reaches the right edge, however wide the window is.</summary>
    private void FitCells()
    {
        var width = Sections.Size.X;
        if (width < ItemCell.CellSize) return;
        var columns = Mathf.FloorToInt((width + Gap) / (ItemCell.CellSize + Gap));
        var side = Mathf.Floor((width + Gap) / columns) - Gap;
        foreach (var cell in CellsIn(Sections)) cell.CustomMinimumSize = new Vector2(side, side);
    }

    /// <summary>Strongest first, by what the item adds.</summary>
    private static IEnumerable<OwnedItem> Strongest(IEnumerable<OwnedItem> items) => items.OrderByDescending(item =>
    {
        var stats = ItemCatalog.Get(item.Type);
        var rocketsPerMinute = stats.ReloadMs > 0 ? 60_000f / stats.ReloadMs : 0f;
        return stats.DamageMin + stats.DamageMax + rocketsPerMinute + stats.Yield;
    });

    private static string CategoryName(ItemCategory category) => category switch
    {
        ItemCategory.Laser => "Lazerler",
        ItemCategory.RocketLauncher => "Roketatarlar",
        ItemCategory.MiningLaser => "Maden lazerleri",
        ItemCategory.CrystalCutter => "Kristal kesiciler",
        _ => category.ToString(),
    };

    // ---- Selling materials ----

    private void FillSale(HangarState state, IReadOnlyDictionary<MaterialType, int> materials)
    {
        var sold = Desk.SellableMaterials(materials.Keys.Select(ItemCell.MaterialKey));
        _sellAll.Visible = sold.Count > 0;
        if (sold.Count == 0) return;
        var worth = Worth.Sum(sold.Select(type => Worth.Of(type, materials[type])));
        _sellAll.Text = $"{(worth.Credits == 0 ? "Hammaddeleri dönüştür" : "Hammaddeleri sat")} (+{UiKit.Money(worth)})";
        _sellAll.TooltipText = "Burada duran, bu istasyonun aldığı bütün hammaddeler.";
    }

    private void OnSellAll()
    {
        if (Desk.State is not { } state || state.MaterialsAt(_shown) is not { } materials) return;
        Desk.Speaker = this;
        Desk.SellMaterials(Desk.SellableMaterials(materials.Keys.Select(ItemCell.MaterialKey)), _shown);
    }

    // ---- Moving ----

    /// <summary>The units set for the one stack picked; 0 (all) otherwise.</summary>
    private int Units() => _amount.Visible ? _amount.Current() : 0;

    protected override void FillMore(HangarState state)
    {
        // One stack: how many of it.
        var stack = Picked.Count == 1 && Picked[0] < 0 ? Picked[0] : 0;
        var held = stack == 0 ? 0
            : ItemCell.MaterialOf(stack) is { } material ? state.MaterialsAt(_shown)?.GetValueOrDefault(material) ?? 0
            : ItemCell.AmmoOf(stack) is { } ammo ? state.StoreAt(_shown)?.Count(ammo) ?? 0
            : state.StoreAt(_shown)?.Count(LoadoutRules.ModuleOf(stack)) ?? 0;
        _amount.Visible = held > 1;
        if (held > 1)
        {
            var all = stack != _amountFor || _amount.Value == _amount.Max; // follows what is held until the player picks less
            _amount.Presets = ItemCell.AmmoOf(stack) is not null ? AmountPicker.AmmoAmounts : AmountPicker.SellAmounts;
            _amount.Max = held;
            if (all) _amount.Value = held;
        }
        _amountFor = stack;
        _sellPicked.Visible = Desk.SellableMaterials(Picked).Count > 0;
        ShowCarry();
    }

    private void ShowCarry()
    {
        var to = Across();
        _carry.Visible = Picked.Count > 0 && to is { } place && Desk.CanCarry(Picked, _shown, place);
        _carry.Text = to?.Kind switch
        {
            PlaceKind.Ship => "Gemiye al",
            PlaceKind.Pet => "Pete ver",
            _ => "İstasyona koy",
        };
    }

    protected override string Move(IReadOnlyCollection<int> keys) => Desk.PutOn(keys.Where(key => !ItemCell.IsSupply(key)).ToList());

    /// <summary>What can be fitted is; everything else goes across.</summary>
    protected override string DoublePress(IReadOnlyCollection<int> keys)
    {
        if (Desk.Docked && Movable(keys.ToList()).Count > 0) return Move(keys);
        return Across() is { } to ? Desk.Carry(keys, _shown, to) : "";
    }

    protected override List<int> Movable(IReadOnlyList<int> keys) =>
        ShownDocked ? Desk.Fits(keys.Where(key => !ItemCell.IsSupply(key))) : [];

    protected override bool Takes(int place, CellDrag drag) => Desk.CanCarry(drag.Keys, drag.From, _shown);

    protected override string Drop(int place, CellDrag drag) => Desk.Carry(drag.Keys, drag.From, _shown);
}
