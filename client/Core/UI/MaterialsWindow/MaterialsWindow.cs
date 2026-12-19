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
/// material may be dragged from here onto it. With a pet, its own hold (what it collects) shows below as a second
/// hold, with a row to pass materials between the two while the pet is out next to the ship
/// (<see cref="PetCatalog.TransferRange"/>). At a station's trade post the <see cref="MaterialTradePanel"/> shows
/// below, to sell them (from both holds).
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
    private Func<bool> _petNear = () => false;
    private double _untilRefresh;

    private VBoxContainer _petSection = null!;
    private ProgressBar _petCargo = null!;
    private Label _petCargoText = null!;
    private GridContainer _petGrid = null!;
    private Label _petEmpty = null!;
    private OptionButton _transferType = null!;
    private AmountPicker _transferAmount = null!;
    private Button _toPet = null!;
    private Button _toShip = null!;
    private string _transferTypes = "";
    private readonly Dictionary<MaterialType, MaterialCell> _petCells = new();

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
        content.AddChild(BuildPetSection());
        _trade = new MaterialTradePanel { Visible = false };
        content.AddChild(_trade);
        var scroll = UiKit.Scroll(content);
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(scroll);
        Resized += FitColumns;
    }

    /// <summary>The pet's hold, its boxes and the transfer row.</summary>
    private Control BuildPetSection()
    {
        _petSection = UiKit.Column(8);
        _petSection.AddChild(new HSeparator());
        _petSection.AddChild(UiKit.Label("Pet Deposu", 14, UiStyle.Heading));
        (_petCargo, _petCargoText) = UiKit.TextBar(new Color(0.55f, 0.85f, 0.5f));
        _petCargo.TooltipText = "Petin kendi deposu: topladıkları buraya girer; dolunca toplamayı bırakır";
        _petSection.AddChild(_petCargo);
        _petGrid = new GridContainer { Columns = 4 };
        _petGrid.AddThemeConstantOverride("h_separation", Gap);
        _petGrid.AddThemeConstantOverride("v_separation", Gap);
        _petSection.AddChild(_petGrid);
        _petEmpty = UiKit.Label("Pet deposu boş.", 13, UiStyle.TextDim);
        _petSection.AddChild(_petEmpty);

        var row = UiKit.Row(6);
        _transferType = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(130, 0) };
        _transferType.ItemSelected += _ => FitTransferAmount();
        row.AddChild(_transferType);
        _transferAmount = new AmountPicker { Presets = AmountPicker.SellAmounts, UpToMax = true, CustomMinimumSize = new Vector2(80, 0) };
        row.AddChild(_transferAmount);
        _toPet = UiKit.Button("Pete ▸", () => Transfer(toPet: true), 28);
        _toShip = UiKit.Button("◂ Gemiye", () => Transfer(toPet: false), 28);
        row.AddChild(_toPet);
        row.AddChild(_toShip);
        _petSection.AddChild(row);
        return _petSection;
    }

    public void Setup(PlayerHangar hangar, Func<bool> atTradePost, Func<bool> atOutpost, Func<bool> petNear)
    {
        _hangar = hangar;
        _atTradePost = atTradePost;
        _atOutpost = atOutpost;
        _petNear = petNear;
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
        if (_petGrid is not null) _petGrid.Columns = _grid.Columns;
    }

    private MaterialType? TransferType =>
        _transferType.Selected >= 0 ? (MaterialType)_transferType.GetItemId(_transferType.Selected) : null;

    /// <summary>The amount can go up to what the fuller of the two holds has of it (the server moves what there is).</summary>
    private void FitTransferAmount()
    {
        if (_hangar?.State is not { } state || TransferType is not { } type) return;
        _transferAmount.Max = Math.Max(1, Math.Max(state.MaterialCount(type), state.PetMaterialCount(type)));
    }

    private void Transfer(bool toPet)
    {
        if (TransferType is not { } type) return;
        _hangar.Send(Shared.Protocol.HangarActionType.PetTransfer, (int)type, _transferAmount.Current(), toPet ? 1 : 0);
    }

    /// <summary>The pet's hold: shown with a pet; the boxes follow what it holds.</summary>
    private void RefreshPet(HangarState state)
    {
        _petSection.Visible = state.Pet is not null;
        if (state.Pet is null) return;
        UiKit.SetBar(_petCargo, state.PetMaterialsHeld, Math.Max(1, state.PetCargoCapacity));
        _petCargoText.Text = $"Pet deposu: {state.PetMaterialsHeld:N0} / {state.PetCargoCapacity:N0}";
        var shown = MaterialCatalog.All.Where(type => state.PetMaterialCount(type) > 0).ToList();
        if (!shown.SequenceEqual(_petCells.Keys))
        {
            UiKit.Clear(_petGrid);
            _petCells.Clear();
            foreach (var type in shown)
            {
                var cell = MaterialCell.Create(type);
                cell.Draggable = false;
                _petGrid.AddChild(cell);
                _petCells[type] = cell;
            }
            FitColumns();
        }
        foreach (var (type, cell) in _petCells)
        {
            cell.Count = state.PetMaterialCount(type);
            cell.QueueRedraw();
        }
        _petEmpty.Visible = shown.Count == 0;

        // The transfer row: the materials in either hold.
        var types = MaterialCatalog.All.Where(type => state.AllMaterialCount(type) > 0).ToList();
        var key = string.Join(",", types);
        if (key != _transferTypes)
        {
            _transferTypes = key;
            var keep = TransferType;
            _transferType.Clear();
            foreach (var type in types) _transferType.AddItem(MaterialCatalog.Get(type).Name, (int)type);
            if (keep is { } kept && types.Contains(kept)) _transferType.Select(types.IndexOf(kept));
            else if (types.Count > 0) _transferType.Select(0);
        }
        FitTransferAmount();
        var near = _petNear();
        var any = types.Count > 0;
        _toPet.Disabled = !near || !any || TransferType is not { } toPet || state.MaterialCount(toPet) == 0 || state.PetCargoRoom == 0;
        _toShip.Disabled = !near || !any || TransferType is not { } toShip || state.PetMaterialCount(toShip) == 0 || state.CargoRoom == 0;
        var why = near ? "" : $"Aktarmak için petin dışarıda ve en fazla {PetCatalog.TransferRange:0} m yakınında olmalı.";
        _toPet.TooltipText = why == "" ? "Seçilen hammaddeyi gemiden pete aktarır" : why;
        _toShip.TooltipText = why == "" ? "Seçilen hammaddeyi petten gemiye aktarır" : why;
        _transferType.Disabled = !any;
        _transferAmount.Disabled = !any;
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
        RefreshPet(state);
        _trade.Visible = _atTradePost() && HangarRules.HeldMaterials(state).Any();
        if (_trade.Visible) _trade.Refresh();
    }
}
