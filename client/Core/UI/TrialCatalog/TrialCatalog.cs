using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Client.UI;

/// <summary>
/// What there is to try out (beside the <see cref="EquipmentPane"/> while <see cref="HangarDesk.Trial"/>): the ship's model to choose
/// and one of every weapon, drone, pet and pet module of the shop, put on as from the inventory (dragged or double pressed), as often as there are
/// slots. What the skills do not allow yet has a padlock.
/// </summary>
[GlobalClass]
public partial class TrialCatalog : CellPane
{
    private OptionButton _model = null!;
    private LineEdit _search = null!;

    protected override HangarState? Shown => Desk.Trial?.State;
    protected override bool CanChange => Desk.Trial is not null;
    protected override bool IsTrial => true;
    protected override string MoveText => "Tak";
    protected override string Hint => "Denemek için gemiye sürükle ya da çift bas.";

    protected override Control BuildHeader()
    {
        var header = UiKit.Column(6);
        _model = new OptionButton { FocusMode = FocusModeEnum.None, ClipText = true, TooltipText = "Denenen gemi; sahip olmadığın gemiler de denenir." };
        foreach (var type in ShipCatalog.PlayerShips) _model.AddItem(ShipCatalog.Get(type).Name);
        _model.ItemSelected += index =>
        {
            if (Desk.Trial is { } trial) Desk.Try(trial.On(ShipCatalog.PlayerShips[(int)index]));
        };
        header.AddChild(_model);
        _search = new LineEdit { PlaceholderText = "Ara", ClearButtonEnabled = true };
        _search.AddThemeFontSizeOverride("font_size", 13);
        _search.TextChanged += _ => Refresh();
        _search.TextSubmitted += _ => _search.ReleaseFocus();
        header.AddChild(_search);
        return header;
    }

    public override void _Ready()
    {
        base._Ready();
        Sections.Resized += FitCells;
    }

    protected override void Fill(HangarState state)
    {
        if (Desk.Trial is not { } trial) return;
        _model.Select(ShipCatalog.PlayerShips.ToList().IndexOf(trial.Model));
        var items = state.Items.Where(item => item.IsStored && Named(ItemCatalog.Get(item.Type).Name)).ToList();
        foreach (var category in Categories)
            AddCells(CategoryName(category), Strongest(items.Where(item => ItemCatalog.Get(item.Type).Category == category)).Select(item => item.Id));
        AddCells("Dronlar", state.Drones.Where(drone => state.ShipWith(drone) is null && Named(DroneCatalog.Get(drone.Type).Name))
            .OrderByDescending(drone => DroneCatalog.Get(drone.Type).Slots).Select(drone => drone.Id));
        AddCells("Pet", state.Pets.Where(pet => state.ShipWith(pet) is null && Named(PetCatalog.Name)).Select(pet => pet.Id));
        AddCells("Pet modülleri", PetCatalog.Modules.Where(module => Named(PetCatalog.ModuleName(module))).Select(LoadoutRules.ModuleKey));
        if (Sections.GetChildCount() == 0) Sections.AddChild(UiKit.Label("Aradığın yok.", 12, UiStyle.TextDim));
        FitCells();

        void AddCells(string title, IEnumerable<int> keys)
        {
            var grid = Flow();
            foreach (var key in keys) Add(grid, ItemCell.Of(state, key, false));
            if (grid.GetChildCount() > 0) AddSection(title, "", grid);
            else grid.Free();
        }
    }

    private bool Named(string name) => name.Contains(_search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase);

    protected override string Move(IReadOnlyCollection<int> keys) => Desk.TryOn(keys);

    protected override List<int> Movable(IReadOnlyList<int> keys) =>
        Desk.Trial is { } trial ? LoadoutRules.Plan(trial.State, keys, LoadoutRules.Anywhere, trial.Ship).Select(step => step.Key).ToList() : [];

    // What is dragged back comes off.
    protected override bool Takes(int place, CellDrag drag) => drag is { Trial: true, Fitted: true };

    protected override string Drop(int place, CellDrag drag) => Desk.Change(trial => trial.TakeOff(drag.Keys));
}
