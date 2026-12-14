using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Protocol;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The raw materials (K): on top the materials side by side with how many the pilot carries, below them what they
/// strengthen (laser ammunition, rockets, shield, speed; <see cref="MaterialCatalog"/>). Dragging a material onto
/// its use asks how many units to put in (1, 5, 10, 50, 100, 1000 or all). At the station "Tümünü Sat" sells them all.
/// </summary>
[GlobalClass]
public partial class MaterialsWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;

    private PlayerHangar _hangar = null!;
    private Func<bool> _isDocked = () => false;
    private double _untilRefresh;

    private readonly Dictionary<MaterialType, MaterialCell> _materials = new();
    private readonly Dictionary<MaterialType, BoostCell> _boosts = new();
    private Button _sell = null!;
    private static readonly int[] Amounts = [1, 5, 10, 50, 100, 1000];
    private ConfirmationDialog? _amountDialog;
    private OptionButton _amount = null!;
    private MaterialType _dropped;

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        Frame.GetNode<Control>("Body").AddChild(column);

        var materials = UiKit.Row(6);
        var boosts = UiKit.Row(6);
        foreach (var type in MaterialCatalog.All)
        {
            var material = MaterialCell.Create(type);
            materials.AddChild(material);
            _materials[type] = material;
            var boost = BoostCell.Create(type);
            boost.MaterialDropped += OnMaterialDropped;
            boosts.AddChild(boost);
            _boosts[type] = boost;
        }
        column.AddChild(materials);
        column.AddChild(boosts);

        _sell = UiKit.Button("Tümünü Sat", OnSellPressed);
        column.AddChild(_sell);
    }

    public void Setup(PlayerHangar hangar, Func<bool> isDocked)
    {
        _hangar = hangar;
        _isDocked = isDocked;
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

    /// <summary>The color a material is drawn in (also in the gains feed).</summary>
    public static Color ColorOf(MaterialType type) => type switch
    {
        MaterialType.Lumen => new Color(0.45f, 0.9f, 1f),
        MaterialType.Pyrox => new Color(1f, 0.6f, 0.3f),
        MaterialType.Aegit => new Color(0.5f, 0.65f, 1f),
        _ => new Color(0.55f, 1f, 0.6f),
    };

    /// <summary>A material dropped on its use: how many units to put in.</summary>
    private void OnMaterialDropped(BoostCell cell)
    {
        if (_hangar?.State is not { } state) return;
        var owned = state.MaterialCount(cell.Material);
        if (owned <= 0) return;
        if (_amountDialog is null)
        {
            _amountDialog = new ConfirmationDialog { OkButtonText = "Güçlendir", CancelButtonText = "Vazgeç" };
            _amount = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(220, 0) };
            _amountDialog.AddChild(_amount);
            _amountDialog.Confirmed += OnAmountConfirmed;
            AddChild(_amountDialog);
        }
        _dropped = cell.Material;
        _amountDialog.Title = $"{MaterialCatalog.Get(cell.Material).Name}: kaç adet?";
        _amount.Clear();
        foreach (var amount in Amounts)
            if (amount < owned) _amount.AddItem(amount.ToString("N0"), amount);
        _amount.AddItem($"Tümü ({owned:N0})", owned);
        _amount.Select(0);
        _amountDialog.PopupCentered();
    }

    private void OnAmountConfirmed()
    {
        if (_amount.Selected >= 0) _hangar.UseMaterial(_dropped, _amount.GetItemId(_amount.Selected));
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        foreach (var (type, cell) in _materials)
        {
            cell.Count = state.MaterialCount(type);
            cell.QueueRedraw();
        }
        foreach (var (type, cell) in _boosts)
        {
            var left = _hangar.BoostLeftMs(type);
            cell.InUse = MaterialCatalog.IsTimed(type) ? left > 0 : state.IsActive(type);
            cell.Left = MaterialCatalog.Get(type).Use switch
            {
                MaterialUse.LaserAmmo => $"{state.LaserBoostRounds:N0} atış",
                MaterialUse.Rocket => $"{state.RocketBoostRounds:N0} roket",
                _ => $"{left / 60_000}:{left / 1000 % 60:00}",
            };
            cell.TooltipText = $"{MaterialCatalog.Get(type).Name} sürükle.";
            cell.QueueRedraw();
        }
        var value = HangarRules.MaterialsValue(state);
        var docked = _isDocked();
        _sell.Text = value > 0 ? $"Tümünü Sat ({UiKit.Money(value, Currency.Credits)})" : "Tümünü Sat";
        _sell.Disabled = !docked || value == 0;
        _sell.TooltipText = docked ? "" : "Yalnızca üs istasyonunda.";
    }

    private void OnSellPressed() => _hangar.Send(HangarActionType.SellMaterials, 0);
}
