using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The assets window (A), like EVE's: everything the pilot owns and where it is, as a tree. The ship flown comes first, then
/// the stations with something at them, nearest first (by portals); a ship opens to what is fitted to it, its drones, its
/// pet and its hold; at a station its parts, blueprints and jobs show too. Things alike are one line with their number and worth (an estimate, <see cref="Worth"/>). The search
/// looks everywhere. It works anywhere and only shows: moving things needs to be there
/// (<see cref="InventoryWindow"/>). A station can be shown on the star chart (<see cref="MapRequested"/>).
/// </summary>
[GlobalClass]
public partial class AssetsWindow : HudWindow
{
    private const int NameColumn = 0;
    private const int CountColumn = 1;
    private const int WorthColumn = 2;

    /// <summary>A line of the tree and what is under it; the key tells it apart, so it stays folded when built again.</summary>
    private sealed record Node(string Key, string Name, string Icon, Color Tint, long Count, Payment Worth, List<Node> Under, int Station = 0);

    /// <summary>The player wants to see a station's map on the star chart.</summary>
    public event Action<int>? MapRequested;

    private PlayerHangar _hangar = null!;
    private LineEdit _search = null!;
    private Label _total = null!;
    private Label _summary = null!;
    private Tree _tree = null!;
    private Button _showMap = null!;
    private int _shownVersion = -1;
    private int _shownMap;
    private bool _filling;
    /// <summary>The lines the player opened; the places are open unless closed.</summary>
    private readonly HashSet<string> _open = new();
    private readonly HashSet<string> _closed = new();

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(column);

        var top = UiKit.Row(10);
        _search = new LineEdit { PlaceholderText = "Bütün istasyonlarda ara", ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _search.TextChanged += _ => Refresh();
        _search.TextSubmitted += _ => _search.ReleaseFocus();
        top.AddChild(_search);
        _total = UiKit.Label("", 14, UiStyle.Amber);
        _total.TooltipText = "Her şeyin tahmini değeri: gemi ve eşyalar mağaza fiyatından, hammaddeler istasyonların ödediğinden.";
        _total.MouseFilter = MouseFilterEnum.Pass;
        top.AddChild(_total);
        column.AddChild(top);

        _tree = new Tree
        {
            Columns = 3, HideRoot = true, ColumnTitlesVisible = true, SelectMode = Tree.SelectModeEnum.Row, FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        SetColumn(NameColumn, "Ad", HorizontalAlignment.Left, 0);
        SetColumn(CountColumn, "Adet", HorizontalAlignment.Right, 70);
        SetColumn(WorthColumn, "Tahmini değer", HorizontalAlignment.Right, 170);
        _tree.ItemCollapsed += OnFolded;
        _tree.ItemSelected += ShowSelected;
        _tree.ItemActivated += OnActivated;
        column.AddChild(_tree);

        var bottom = UiKit.Row(10);
        _summary = UiKit.Label("", 12, UiStyle.TextDim);
        _summary.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _summary.ClipText = true;
        bottom.AddChild(_summary);
        _showMap = UiKit.Button("Haritada göster", () =>
        {
            if (SelectedStation() is > 0 and var station) MapRequested?.Invoke(station);
        }, 26);
        bottom.AddChild(_showMap);
        column.AddChild(bottom);
    }

    private void SetColumn(int column, string title, HorizontalAlignment align, int width)
    {
        _tree.SetColumnTitle(column, title);
        _tree.SetColumnTitleAlignment(column, align);
        _tree.SetColumnExpand(column, width == 0);
        _tree.SetColumnClipContent(column, true);
        if (width > 0) _tree.SetColumnCustomMinimumWidth(column, width);
    }

    public void Setup(PlayerHangar hangar)
    {
        _hangar = hangar;
        _hangar.Changed += OnHangarChanged;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (_hangar is not null) _hangar.Changed -= OnHangarChanged;
    }

    protected override void OnOpened() => Refresh();

    private void OnHangarChanged()
    {
        if (Visible && _hangar.Version != _shownVersion) Refresh();
    }

    public override void _Process(double delta)
    {
        // On another map the distances are others.
        if (Visible && NetworkClient.Instance.CurrentMap?.Id is { } map && map != _shownMap) Refresh();
    }

    // ---- The tree ----

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        _shownVersion = _hangar.Version;
        _shownMap = NetworkClient.Instance.CurrentMap?.Id ?? 0;
        var nodes = Places(state);
        _total.Text = UiKit.Money(Worth.Sum(nodes.Select(node => node.Worth)));
        var stations = nodes.Count(node => node.Station > 0);
        _summary.Text = $"{state.Ships.Count} gemi, {stations} istasyon"
            + (state.Jobs.Count > 0 ? $" · {state.Jobs.Count} üretim işi sürüyor ya da teslim bekliyor ({KeyBindings.Label(KeyAction.Industry)})" : "");
        var search = _search.Text.Trim();
        _filling = true;
        _tree.Clear();
        var root = _tree.CreateItem();
        foreach (var node in search.Length == 0 ? nodes : nodes.Select(node => Matching(node, search)).OfType<Node>()) AddLine(root, node, 0, search.Length > 0);
        if (root.GetChildCount() == 0) _tree.CreateItem(root).SetText(NameColumn, "Aradığın hiçbir istasyonda yok.");
        _filling = false;
        ShowSelected();
    }

    private void AddLine(TreeItem parent, Node node, int depth, bool found)
    {
        var line = _tree.CreateItem(parent);
        line.SetMetadata(NameColumn, node.Key);
        line.SetMetadata(CountColumn, node.Station);
        line.SetText(NameColumn, node.Name);
        line.SetTooltipText(NameColumn, node.Name);
        if (UiStyle.Icon(node.Icon) is { } icon)
        {
            line.SetIcon(NameColumn, icon);
            line.SetIconMaxWidth(NameColumn, 16);
            line.SetIconModulate(NameColumn, node.Tint);
        }
        if (depth == 0) line.SetCustomColor(NameColumn, UiStyle.Heading);
        line.SetText(CountColumn, node.Count > 0 ? node.Count.ToString("N0") : "");
        line.SetText(WorthColumn, UiKit.Money(node.Worth));
        line.SetCustomColor(WorthColumn, UiStyle.TextDim);
        foreach (var column in new[] { CountColumn, WorthColumn }) line.SetTextAlignment(column, HorizontalAlignment.Right);
        foreach (var under in node.Under) AddLine(line, under, depth + 1, found);
        line.Collapsed = !found && node.Under.Count > 0 && (depth == 0 ? _closed.Contains(node.Key) : !_open.Contains(node.Key));
    }

    private void OnFolded(TreeItem line)
    {
        if (_filling || _search.Text.Trim().Length > 0) return;
        var key = line.GetMetadata(NameColumn).AsString();
        if (line.Collapsed)
        {
            _open.Remove(key);
            _closed.Add(key);
        }
        else
        {
            _open.Add(key);
            _closed.Remove(key);
        }
    }

    /// <summary>A double press folds or unfolds.</summary>
    private void OnActivated()
    {
        if (_tree.GetSelected() is { } line && line.GetChildCount() > 0) line.Collapsed = !line.Collapsed;
    }

    /// <summary>The station the chosen line is at (0: none, or on the ship flown).</summary>
    private int SelectedStation()
    {
        for (var line = _tree.GetSelected(); line is not null; line = line.GetParent())
            if (line.GetMetadata(CountColumn) is { VariantType: Variant.Type.Int } at && at.AsInt32() > 0) return at.AsInt32();
        return 0;
    }

    private void ShowSelected()
    {
        _showMap.Disabled = SelectedStation() == 0;
        _showMap.TooltipText = _showMap.Disabled ? "Önce bir istasyonu ya da oradaki bir şeyi seç." : "";
    }

    /// <summary>The node with only what matches the search under it (all of it when its own name does); null: nothing does.</summary>
    private static Node? Matching(Node node, string search)
    {
        if (node.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)) return node;
        var under = node.Under.Select(child => Matching(child, search)).OfType<Node>().ToList();
        return under.Count == 0 ? null : node with { Under = under };
    }

    // ---- What is where ----

    private static List<Node> Places(HangarState state)
    {
        var places = new List<Node> { ShipNode(state, state.ActiveShip, "Uçtuğun gemi: ") };
        var here = NetworkClient.Instance.CurrentMap?.Id;
        var stations = state.Ships.Select(ship => ship.Station).Concat(state.Stations.Keys).Concat(state.Jobs.Select(job => job.Station))
            .Concat(state.Blueprints.Where(plan => plan.At.Kind == PlaceKind.Station).Select(plan => plan.At.Id))
            .Concat(state.Items.Where(item => item.IsStored).Select(item => item.At).Concat(state.Drones.Select(drone => drone.At)).Concat(state.Pets.Select(pet => pet.At))
                .Where(place => place.Kind == PlaceKind.Station).Select(place => place.Id))
            .Where(id => id != 0 && MapCatalog.Find(id) is not null).Distinct();
        foreach (var (id, jumps) in stations.Select(id => (Id: id, Jumps: here is { } from ? MapCatalog.PortalsBetween(from, id) : 0))
                     .OrderBy(station => station.Id != here).ThenBy(station => station.Jumps).ThenBy(station => station.Id))
        {
            var key = $"station:{id}";
            var ships = state.Ships.Where(ship => ship.Id != state.ActiveShip && ship.Station == id).Select(ship => ShipNode(state, ship.Id)).ToList();
            var under = ships.Concat(Contents(state, Place.AtStation(id), key)).Concat(Jobs(state, id, key)).ToList();
            if (under.Count == 0) continue;
            var far = id == here ? "bu haritada" : jumps == 0 ? "bu sistemde" : $"{jumps} portal uzakta";
            places.Add(new Node(key, $"{MapCatalog.Get(id).Name} istasyonu · {far}", "Hangar", UiStyle.Accent, 0, Worth.Sum(under.Select(node => node.Worth)), under, id));
        }
        return places;
    }

    private static Node ShipNode(HangarState state, ShipId ship, string before = "")
    {
        var key = $"ship:{ship.Value}";
        var under = new List<Node>();
        void Group(string name, string icon, List<Node> nodes, int? count = null)
        {
            if (nodes.Count > 0)
                under.Add(new Node($"{key}:{name}", name, icon, UiStyle.Text, count ?? nodes.Sum(node => node.Count), Worth.Sum(nodes.Select(node => node.Worth)), nodes));
        }
        Group("Takılı silahlar", "Weapon", Items(state.ItemsOn(ship)));
        var drones = state.DronesOf(ship).ToList();
        Group("Dronlar", "Drone", Drones(drones).Concat(Items(drones.SelectMany(drone => state.ItemsOnDrone(drone.Id, ship)))).ToList(), drones.Count);
        if (state.PetOf(ship) is { } pet) under.Add(PetNode(pet, key, Items(state.ItemsOnPet(ship))));
        Group("Depo", "Inventory", Contents(state, Place.InShip(ship), key));
        return new Node(key, before + state.ShipName(ship), "Ship", UiStyle.Text, 0, Worth.Of(state, ship), under);
    }

    /// <summary>What is kept in a place, things alike together.</summary>
    private static List<Node> Contents(HangarState state, Place place, string key)
    {
        var nodes = Items(state.Items.Where(item => item.IsStored && item.At == place));
        nodes.AddRange(Drones(state.Drones.Where(drone => state.ShipWith(drone) is null && drone.At == place)));
        nodes.AddRange(state.Pets.Where(pet => state.ShipWith(pet) is null && pet.At == place).Select(pet => PetNode(pet, key, [])));
        AddBlueprints();
        if (state.StoreAt(place) is not { } store) return nodes;
        nodes.AddRange(store.PetModules.OrderBy(held => held.Key)
            .Select(held => Line(PetCatalog.ModuleName(held.Key), "Pet", ItemCell.ModuleTint(held.Key), held.Value, Worth.Of(held.Key, held.Value))));
        nodes.AddRange(AmmoCatalog.Lasers.Concat(AmmoCatalog.Rockets).Where(type => store.Count(type) > 0)
            .Select(type => Line(AmmoCatalog.Get(type).Name, AmmoCatalog.IsRocket(type) ? "Rocket" : "Ammo", UiStyle.AmmoColor(type), store.Count(type), Worth.Of(type, store.Count(type)))));
        nodes.AddRange(Materials(store.Materials));
        nodes.AddRange(RefineCatalog.All.Where(type => store.Count(type) > 0)
            .Select(type => Line(RefineCatalog.Get(type).Name, "Industry", UiStyle.PartColor(type), store.Count(type), Worth.Of(type, store.Count(type)))));
        return nodes;

        void AddBlueprints()
        {
            var plans = state.Blueprints.Where(plan => plan.At == place).OrderBy(plan => plan.IsCopy).ThenBy(plan => plan.Product.ToId()).ToList();
            if (plans.Count == 0) return;
            var lines = plans.GroupBy(IndustryPlansPanel.PlanName)
                .Select(kind => Line(kind.Key, "Industry", UiStyle.BlueprintColor, kind.Count(), Worth.Sum(kind.Select(Worth.Of)))).ToList();
            nodes.Add(new Node($"{key}:plans", "Planlar", "Industry", UiStyle.BlueprintColor, plans.Count, Worth.Sum(lines.Select(line => line.Worth)), lines));
        }
    }

    /// <summary>The jobs at a station, with the time left.</summary>
    private static IEnumerable<Node> Jobs(HangarState state, int station, string key)
    {
        var jobs = state.Jobs.Where(job => job.Station == station).OrderBy(job => job.EndsMs)
            .Select(job => Line($"{IndustryBuildPanel.Text(job)} · {(job.IsDone ? "teslim bekliyor" : IndustryBuildPanel.Time(job.LeftMs))}", "Clock",
                job.IsDone ? UiStyle.Good : UiStyle.Text, 0, default)).ToList();
        if (jobs.Count > 0) yield return new Node($"{key}:jobs", "Üretim işleri", "Clock", UiStyle.Text, jobs.Count, default, jobs);
    }

    private static List<Node> Items(IEnumerable<OwnedItem> items) => items.GroupBy(item => item.Type)
        .OrderBy(group => ItemCatalog.Get(group.Key).Category).ThenByDescending(group => ItemCatalog.Get(group.Key).Price)
        .Select(group => Line(ItemCatalog.Get(group.Key).Name, UiStyle.IconName(ItemCatalog.Get(group.Key).Category), UiStyle.TierColor(group.Key),
            group.Count(), Worth.Sum(group.Select(Worth.Of)))).ToList();

    private static List<Node> Drones(IEnumerable<OwnedDrone> drones) => drones.GroupBy(drone => drone.Type).OrderByDescending(group => group.Key)
        .Select(group => Line(DroneCatalog.Get(group.Key).Name, "Drone", ItemCell.DroneTint(group.Key),
            group.Count(), Worth.Sum(group.Select(drone => Worth.Of(drone.Type))))).ToList();

    private static IEnumerable<Node> Materials(IReadOnlyDictionary<MaterialType, int> materials) => MaterialCatalog.All.Where(materials.ContainsKey)
        .Select(type => Line(MaterialCatalog.Get(type).Name, "Material", UiStyle.MaterialColor(type), materials[type], Worth.Of(type, materials[type])));

    /// <summary>A pet with its modules, its hold and what it wears.</summary>
    private static Node PetNode(OwnedPet pet, string key, List<Node> fitted)
    {
        var under = fitted.Concat(pet.Fitted.Select(module => Line(PetCatalog.ModuleName(module), "Pet", ItemCell.ModuleTint(module), 1, Worth.Of(module))))
            .Concat(Materials(pet.Materials)).ToList();
        return new Node($"{key}:pet:{pet.Id}", PetCatalog.Name, "Pet", ItemCell.PetTint, 1, Worth.Of(pet) + Worth.Sum(fitted.Select(node => node.Worth)), under);
    }

    private static Node Line(string name, string icon, Color tint, long count, Payment worth) => new("", name, icon, tint, count, worth, []);
}
