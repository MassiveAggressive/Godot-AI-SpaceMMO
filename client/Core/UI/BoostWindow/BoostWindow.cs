using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Strengthening with raw materials (T): on top the materials that strengthen something, with how many are in the
/// hold; below, what they strengthen (laser, rockets, shield, speed; <see cref="BoostCell"/>) with what is left of
/// each boost. A material dragged onto what it strengthens (from here or from the hold) asks how many units to put in;
/// pressing a boost opens a small dialog listing the materials that strengthen it and the amount. Either dialog closes
/// once the material is put in. Laser and rocket boosts are used up shot by shot; shield and speed boosts run out in
/// real time (<see cref="HangarState.BoostEndsMs"/>), played or not.
/// </summary>
[GlobalClass]
public partial class BoostWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;
    private static readonly int[] Amounts = [1, 5, 10, 50, 100, 1000];
    private static readonly MaterialUse[] Uses = [MaterialUse.LaserAmmo, MaterialUse.Rocket, MaterialUse.Shield, MaterialUse.Speed];

    private PlayerHangar _hangar = null!;
    private double _untilRefresh;

    private readonly Dictionary<MaterialType, MaterialCell> _materials = new();
    private readonly Dictionary<MaterialUse, BoostCell> _boosts = new();

    private ConfirmationDialog? _dialog;
    private OptionButton _material = null!;
    private OptionButton _amount = null!;

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(column);

        column.AddChild(UiKit.Label("Hammaddeler", 13, UiStyle.TextDim));
        var materials = UiKit.Row(6);
        foreach (var type in MaterialCatalog.Boosting)
        {
            var cell = MaterialCell.Create(type);
            cell.TooltipText = MaterialsWindow.Describe(type) + "\nGüçlendireceği şeyin üstüne sürükle.";
            materials.AddChild(cell);
            _materials[type] = cell;
        }
        column.AddChild(materials);

        column.AddChild(UiKit.Label("Güçlendir", 13, UiStyle.TextDim));
        var boosts = UiKit.Row(6);
        foreach (var use in Uses)
        {
            var cell = BoostCell.Create(use);
            cell.MaterialDropped += (_, material) => Ask(use, material);
            cell.Pressed += _ => Ask(use, null);
            boosts.AddChild(cell);
            _boosts[use] = cell;
        }
        column.AddChild(boosts);
    }

    public void Setup(PlayerHangar hangar)
    {
        _hangar = hangar;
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
        if (!Visible) return;
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        Refresh();
    }

    /// <summary>
    /// The small dialog: which material (those that strengthen <paramref name="use"/> and are in the hold; the dropped
    /// one chosen) and how many units.
    /// </summary>
    private void Ask(MaterialUse use, MaterialType? dropped)
    {
        if (_hangar?.State is not { } state) return;
        var usable = MaterialCatalog.For(use).Where(type => state.MaterialCount(type) > 0).ToList();
        var title = _boosts[use].Title;
        if (usable.Count == 0)
        {
            var names = string.Join(", ", MaterialCatalog.For(use).Select(type => MaterialCatalog.Get(type).Name));
            ShowEmpty($"{title}: deponda onu güçlendirecek hammadde yok ({names}).");
            return;
        }
        if (_dialog is null)
        {
            _dialog = new ConfirmationDialog { OkButtonText = "Güçlendir", CancelButtonText = "Vazgeç" };
            var rows = UiKit.Column(6);
            _material = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(240, 0) };
            _material.ItemSelected += _ => FillAmounts();
            _amount = new OptionButton { FocusMode = FocusModeEnum.None };
            rows.AddChild(_material);
            rows.AddChild(_amount);
            _dialog.AddChild(rows);
            _dialog.Confirmed += OnConfirmed;
            AddChild(_dialog);
        }
        _dialog.Title = $"{title} güçlendir";
        _material.Clear();
        foreach (var type in usable)
            _material.AddItem($"{MaterialCatalog.Get(type).Name} ({state.MaterialCount(type):N0})", (int)type);
        _material.Select(dropped is { } one && usable.Contains(one) ? usable.IndexOf(one) : 0);
        FillAmounts();
        _dialog.PopupCentered();
    }

    private AcceptDialog? _emptyDialog;

    private void ShowEmpty(string text)
    {
        _emptyDialog ??= new AcceptDialog { Title = "Güçlendir", OkButtonText = "Tamam" };
        if (_emptyDialog.GetParent() is null) AddChild(_emptyDialog);
        _emptyDialog.DialogText = text;
        _emptyDialog.PopupCentered();
    }

    private void FillAmounts()
    {
        if (_hangar?.State is not { } state || _material.Selected < 0) return;
        var owned = state.MaterialCount((MaterialType)_material.GetItemId(_material.Selected));
        _amount.Clear();
        foreach (var amount in Amounts)
            if (amount < owned) _amount.AddItem(amount.ToString("N0"), amount);
        _amount.AddItem($"Tümü ({owned:N0})", owned);
        _amount.Select(0);
    }

    private void OnConfirmed()
    {
        if (_material.Selected < 0 || _amount.Selected < 0) return;
        _hangar.UseMaterial((MaterialType)_material.GetItemId(_material.Selected), _amount.GetItemId(_amount.Selected));
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        foreach (var (type, cell) in _materials)
        {
            cell.Count = state.MaterialCount(type);
            cell.QueueRedraw();
        }
        foreach (var (use, cell) in _boosts)
        {
            switch (use)
            {
                case MaterialUse.LaserAmmo:
                    cell.InUse = state.LaserBoostRounds > 0;
                    cell.Left = $"{state.LaserBoostRounds:N0} atış";
                    break;
                case MaterialUse.Rocket:
                    cell.InUse = state.RocketBoostRounds > 0;
                    cell.Left = $"{state.RocketBoostRounds:N0} roket";
                    break;
                default:
                    var left = MaterialCatalog.For(use).Select(_hangar.BoostLeftMs).DefaultIfEmpty(0).Max();
                    cell.InUse = left > 0;
                    cell.Left = left >= 3_600_000
                        ? $"{left / 3_600_000}:{left / 60_000 % 60:00}:{left / 1000 % 60:00}"
                        : $"{left / 60_000}:{left / 1000 % 60:00}";
                    break;
            }
            cell.TooltipText = cell.InUse && use is MaterialUse.Shield or MaterialUse.Speed
                ? $"{cell.Title}: {System.DateTime.Now.AddMilliseconds(MaterialCatalog.For(use).Select(_hangar.BoostLeftMs).Max()):HH:mm}'de biter. Basınca güçlendir."
                : $"{cell.Title}: bas ya da hammaddeyi üstüne sürükle.";
            cell.QueueRedraw();
        }
    }
}
