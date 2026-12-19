using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The ship's hold (K), resizable: on top how full it is (<see cref="HangarState.MaterialsHeld"/> of
/// <see cref="HangarState.CargoCapacity"/>), below it a box for each material in the hold (only those; the grid's
/// columns follow the width). Nothing is strengthened here (that is the <see cref="BoostWindow"/>'s), but a boosting
/// material may be dragged from here onto it. At a station's trade post the <see cref="MaterialTradePanel"/> shows
/// below, to sell them.
/// </summary>
[GlobalClass]
public partial class MaterialsWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;
    private const int Gap = 6;

    /// <summary>The colour energy is shown in.</summary>
    public static readonly Color EnergyColor = new(1f, 0.85f, 0.3f);

    private PlayerHangar _hangar = null!;
    private Func<bool> _atTradePost = () => false;
    private Func<bool> _atOutpost = () => false;
    private double _untilRefresh;

    private ProgressBar _cargo = null!;
    private Label _cargoText = null!;
    private GridContainer _grid = null!;
    private Label _empty = null!;
    private MaterialTradePanel _trade = null!;
    private readonly Dictionary<MaterialType, MaterialCell> _cells = new();

    public override void _Ready()
    {
        base._Ready();
        var column = UiKit.Column(8);
        column.SizeFlagsVertical = SizeFlags.ExpandFill;
        Frame.GetNode<Control>("Body").AddChild(column);

        (_cargo, _cargoText) = UiKit.TextBar(new Color(0.35f, 0.75f, 0.9f));
        _cargo.TooltipText = "Depo: geminin taşıyabileceği hammadde";
        column.AddChild(_cargo);

        var content = UiKit.Column(10);
        content.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _grid = new GridContainer { Columns = 4 };
        _grid.AddThemeConstantOverride("h_separation", Gap);
        _grid.AddThemeConstantOverride("v_separation", Gap);
        content.AddChild(_grid);
        _empty = UiKit.Label("Depo boş. Yaratıkların bıraktığı kutuları ve kristalleri topla.", 13, UiStyle.TextDim, wrap: true);
        content.AddChild(_empty);
        _trade = new MaterialTradePanel { Visible = false };
        content.AddChild(_trade);
        var scroll = UiKit.Scroll(content);
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(scroll);
        Resized += FitColumns;
    }

    public void Setup(PlayerHangar hangar, Func<bool> atTradePost, Func<bool> atOutpost)
    {
        _hangar = hangar;
        _atTradePost = atTradePost;
        _atOutpost = atOutpost;
        _trade.Setup(hangar, atOutpost);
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

    /// <summary>The colour a material is drawn in (boxes, crystals, the gains feed).</summary>
    public static Color ColorOf(MaterialType type) => type switch
    {
        MaterialType.Lumen => new Color(1f, 0.45f, 0.35f),
        MaterialType.Pyrox => new Color(1f, 0.72f, 0.3f),
        MaterialType.Aegit => new Color(0.72f, 0.78f, 0.9f),
        MaterialType.Velox => new Color(0.45f, 0.7f, 1f),
        MaterialType.Quartz => new Color(0.85f, 0.92f, 1f),
        MaterialType.Amethyst => new Color(0.75f, 0.45f, 1f),
        MaterialType.Iridium => new Color(1f, 0.35f, 0.55f),
        MaterialType.Helium3 => new Color(0.6f, 1f, 0.85f),
        _ => new Color(0.55f, 1f, 0.45f),
    };

    /// <summary>What a material is for, in a tooltip.</summary>
    public static string Describe(MaterialType type) => $"{MaterialCatalog.Get(type).Name}: {Use(type)}";

    /// <summary>What a material is for, in a sentence.</summary>
    public static string Use(MaterialType type) => MaterialCatalog.Get(type).Use switch
    {
        MaterialUse.LaserAmmo => $"Tanesi {MaterialCatalog.LaserRoundsPerUnit} lazer atışını %10 güçlendirir.",
        MaterialUse.Rocket => "Tanesi bir roketi %10 güçlendirir.",
        MaterialUse.Shield => $"Tanesi kalkanı {MaterialCatalog.GeneratorBoostMs / 60_000} dakika %10 güçlendirir (gerçek zamanla).",
        MaterialUse.Speed => $"Tanesi hızı {MaterialCatalog.GeneratorBoostMs / 60_000} dakika %10 güçlendirir (gerçek zamanla).",
        _ => "Korsan hammaddesi: hiçbir şeyi güçlendirmez, 5-2'deki karakolda Enerjiye çevrilir.",
    };

    private void FitColumns()
    {
        if (_grid is null) return;
        var width = Size.X - 40;
        _grid.Columns = Math.Max(1, (int)((width + Gap) / (MaterialCell.CellSize + Gap)));
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        var held = state.MaterialsHeld;
        var capacity = state.CargoCapacity;
        UiKit.SetBar(_cargo, held, Math.Max(1, capacity));
        _cargoText.Text = $"Depo: {held:N0} / {capacity:N0}";

        var shown = MaterialCatalog.All.Where(type => state.MaterialCount(type) > 0).ToList();
        if (!shown.SequenceEqual(_cells.Keys))
        {
            UiKit.Clear(_grid);
            _cells.Clear();
            foreach (var type in shown)
            {
                var cell = MaterialCell.Create(type);
                cell.TooltipText = Describe(type);
                _grid.AddChild(cell);
                _cells[type] = cell;
            }
            FitColumns();
        }
        foreach (var (type, cell) in _cells)
        {
            cell.Count = state.MaterialCount(type);
            cell.QueueRedraw();
        }
        _empty.Visible = shown.Count == 0;
        _trade.Visible = _atTradePost() && shown.Count > 0;
        if (_trade.Visible) _trade.Refresh();
    }
}
