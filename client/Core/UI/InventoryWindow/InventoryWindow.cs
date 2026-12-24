using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The inventory window (R): everything the ship being edited (<see cref="HangarDesk.Ship"/>) does not use, in foldable
/// sections by kind, strongest first: weapons, drones, pets and the pet modules that are in no pet; kinds the pilot has none
/// of are left out. What other ships do with a thing does not matter: the pool is shared, only one ship flies at a time.
/// Things are dragged from here onto the <see cref="EquipmentWindow"/> (or double pressed), and back here to take them off;
/// items and drones can be sold.
/// </summary>
[GlobalClass]
public partial class InventoryWindow : CellWindow
{
    private static readonly ItemCategory[] Categories =
        [ItemCategory.Laser, ItemCategory.RocketLauncher, ItemCategory.MiningLaser, ItemCategory.CrystalCutter];

    private Label _count = null!;
    private Label _for = null!;
    private readonly HashSet<string> _folded = new();

    protected override string MoveText => "Tak";
    protected override string Hint => "Ekipman penceresine sürükle ya da çift bas.";

    protected override Control BuildHeader()
    {
        var header = UiKit.Row(8);
        _count = UiKit.Label("", 13, UiStyle.Text);
        header.AddChild(_count);
        _for = UiKit.Label("", 12, UiStyle.TextDim);
        _for.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _for.HorizontalAlignment = HorizontalAlignment.Right;
        _for.ClipText = true;
        header.AddChild(_for);
        return header;
    }

    public override void _Ready()
    {
        base._Ready();
        Sections.Resized += FitCells;
    }

    protected override void Fill(HangarState state)
    {
        var ship = Desk.Ship(state);
        var free = state.Items.Where(item => !item.IsTakenIn(ship)).ToList();
        var drones = state.Drones.Except(state.DronesOf(ship)).OrderByDescending(drone => DroneCatalog.Get(drone.Type).Slots).ToList();
        var pets = state.Pets.Where(pet => pet != state.PetOf(ship)).ToList();
        var modules = PetCatalog.Modules.Where(module => state.PetModules.GetValueOrDefault(module) > 0).ToList();
        var count = free.Count + drones.Count + pets.Count + state.PetModules.Values.Sum();
        _count.Text = $"{count} eşya";
        _for.Text = $"Gemi: {state.ShipName(ship)}";
        _for.TooltipText = "Bu geminin üstünde olmayan her şey. Başka gemilerin kullandıkları da görünür: eşyalar ortaktır, aynı anda tek gemi uçar.";
        _for.MouseFilter = MouseFilterEnum.Pass;

        foreach (var category in Categories)
            AddSection(CategoryName(category), Strongest(free.Where(item => ItemCatalog.Get(item.Type).Category == category))
                .Select(item => ItemCell.Of(state, item.Id, false)).ToList());
        AddSection("Dronlar", drones.Select(drone => ItemCell.Of(state, drone.Id, false)).ToList());
        AddSection("Petler", pets.Select(pet => ItemCell.Of(state, pet.Id, false)).ToList());
        AddSection("Pet modülleri", modules.Select(module =>
        {
            var cell = ItemCell.Of(state, LoadoutRules.ModuleKey(module), false);
            cell.Count = state.PetModules[module];
            return cell;
        }).ToList());
        if (count == 0) Sections.AddChild(UiKit.Label("Boş. Mağazadan silah, dron, pet ve modül alabilirsin (B).", 12, UiStyle.TextDim, wrap: true));
        FitCells();
    }

    private void AddSection(string title, List<ItemCell> cells)
    {
        if (cells.Count == 0) return;
        var section = new FoldableContainer { Title = $"{title}  ({cells.Sum(cell => cell.Count)})", Folded = _folded.Contains(title) };
        section.AddThemeFontSizeOverride("font_size", 13);
        section.FoldingChanged += folded =>
        {
            if (folded) _folded.Add(title);
            else _folded.Remove(title);
        };
        var grid = Flow();
        foreach (var cell in cells) Add(grid, cell);
        section.AddChild(grid);
        Sections.AddChild(section);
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

    protected override string Move(IReadOnlyCollection<int> keys) => Desk.PutOn(keys);

    protected override List<int> Movable(IReadOnlyList<int> keys) => Desk.Fits(keys);

    protected override bool Takes(int place, IReadOnlyList<int> keys, bool fitted) => fitted;

    protected override string Drop(int place, IReadOnlyList<int> keys, bool fitted) => fitted ? Desk.TakeOff(keys) : "";
}
