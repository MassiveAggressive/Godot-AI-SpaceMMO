using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Client.Economy;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// The holds (K), resizable, in two halves: the ship's on the left, the pet's on the right (only with a pet), each
/// with how full it is and a box for each material in it (the grids' columns follow the width). Between them
/// "▸" moves everything from the ship to the pet and "◂" back, the picked materials first (while there is room).
/// Materials are picked like files (a press picks one, Ctrl adds or drops one, Shift picks a range) and dragged, all
/// the picked ones together, onto the other hold; a double press moves one. Passing them needs the pet next to the
/// ship (<see cref="PetCatalog.TransferRange"/>) while it is out; a pet put away is aboard, so it always can.
/// Nothing is strengthened here (that is the <see cref="BoostWindow"/>'s), but a boosting material may be dragged from
/// the ship's hold onto it. At a station the <see cref="MaterialTradePanel"/> shows below, to sell them (from both
/// holds) or, at the outpost, turn pirate ones into energy.
/// </summary>
[GlobalClass]
public partial class MaterialsWindow : HudWindow
{
    private const double RefreshSeconds = 0.5;
    private const int Gap = 6;

    /// <summary>The colour energy is shown in.</summary>
    public static readonly Color EnergyColor = new(1f, 0.85f, 0.3f);

    private PlayerHangar _hangar = null!;
    private Func<bool> _atStation = () => false;
    private Func<bool> _atOutpost = () => false;
    private Func<bool> _petNear = () => false;
    private double _untilRefresh;

    private Hold _ship = null!;
    private Hold _pet = null!;
    private Control _middle = null!;
    private Button _toPet = null!;
    private Button _toShip = null!;
    private MaterialTradePanel _trade = null!;

    /// <summary>One of the two holds: its half of the window, its boxes and what is picked in it.</summary>
    private sealed class Hold
    {
        public required bool IsPet;
        public required Control Panel;
        public required ProgressBar Bar;
        public required Label BarText;
        public required GridContainer Grid;
        public required Label Empty;
        public readonly Dictionary<MaterialType, MaterialCell> Cells = new();
        public readonly List<MaterialType> Picked = new();
        public MaterialType? Anchor;
        /// <summary>A press on one of several picked: on release it picks only that one, unless it was dragged.</summary>
        public MaterialType? CollapseTo;
    }

    public override void _Ready()
    {
        base._Ready();
        CustomMinimumSize = new Vector2(Math.Max(CustomMinimumSize.X, 520), Math.Max(CustomMinimumSize.Y, 280));
        var column = UiKit.Column(8);
        column.SizeFlagsVertical = SizeFlags.ExpandFill;
        Frame.GetNode<Control>("Body").AddChild(column);

        var holds = UiKit.Row(6);
        holds.SizeFlagsVertical = SizeFlags.ExpandFill;
        _ship = BuildHold(false, "Gemi", new Color(0.35f, 0.75f, 0.9f), "Depo: geminin taşıyabileceği hammadde",
            "Depo boş. Yaratıkların bıraktığı kutuları topla ya da maden kaz.");
        _pet = BuildHold(true, "Pet", new Color(0.55f, 0.85f, 0.5f),
            "Petin kendi deposu: topladıkları buraya girer; dolunca toplamayı bırakır", "Pet deposu boş.");
        holds.AddChild(_ship.Panel);
        holds.AddChild(_middle = BuildMiddle());
        holds.AddChild(_pet.Panel);
        column.AddChild(holds);

        _trade = new MaterialTradePanel { Visible = false };
        column.AddChild(_trade);
        Resized += FitColumns;
    }

    private Hold BuildHold(bool isPet, string title, Color fill, string barTip, string empty)
    {
        var column = UiKit.Column(6);
        column.AddChild(UiKit.Label(title, 14, UiStyle.Heading));
        var (bar, text) = UiKit.TextBar(fill);
        bar.TooltipText = barTip;
        column.AddChild(bar);
        var grid = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Pass };
        grid.AddThemeConstantOverride("h_separation", Gap);
        grid.AddThemeConstantOverride("v_separation", Gap);
        var boxes = UiKit.Column(6);
        boxes.MouseFilter = MouseFilterEnum.Pass;
        boxes.AddChild(grid);
        var emptyLabel = UiKit.Label(empty, 13, UiStyle.TextDim, wrap: true);
        boxes.AddChild(emptyLabel);
        var scroll = UiKit.Scroll(boxes);
        // Two rows of boxes stay in sight: the window grows when the sale section shows below at a station.
        scroll.CustomMinimumSize = new Vector2(0, 2 * MaterialCell.CellSize + Gap);
        column.AddChild(scroll);
        var panel = UiKit.Inset(column, 8);
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        panel.SizeFlagsVertical = SizeFlags.ExpandFill;
        var hold = new Hold { IsPet = isPet, Panel = panel, Bar = bar, BarText = text, Grid = grid, Empty = emptyLabel };
        // Dropping anywhere on a hold's half is enough, not only on a box.
        foreach (var target in new Control[] { panel, scroll, bar })
            target.SetDragForwarding(
                Callable.From<Vector2, Variant>(_ => default),
                Callable.From<Vector2, Variant, bool>((_, data) => CanDrop(data, hold)),
                Callable.From<Vector2, Variant>((_, data) => Drop(data, hold)));
        return hold;
    }

    /// <summary>The two buttons between the holds.</summary>
    private Control BuildMiddle()
    {
        var middle = UiKit.Column(8);
        middle.Alignment = BoxContainer.AlignmentMode.Center;
        _toPet = UiKit.Button("▸", () => MoveAll(toPet: true), 40);
        _toShip = UiKit.Button("◂", () => MoveAll(toPet: false), 40);
        foreach (var button in new[] { _toPet, _toShip })
        {
            button.CustomMinimumSize = new Vector2(40, 40);
            button.AddThemeFontSizeOverride("font_size", 18);
            middle.AddChild(button);
        }
        return middle;
    }

    public void Setup(PlayerHangar hangar, Func<bool> atStation, Func<bool> atOutpost, Func<bool> petNear)
    {
        _hangar = hangar;
        _atStation = atStation;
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
        MaterialType.Iron => new Color(0.62f, 0.5f, 0.45f),
        MaterialType.Copper => new Color(0.95f, 0.5f, 0.25f),
        MaterialType.Nickel => new Color(0.65f, 0.75f, 0.6f),
        MaterialType.Gold => new Color(1f, 0.82f, 0.2f),
        MaterialType.Platinum => new Color(0.9f, 0.9f, 0.95f),
        MaterialType.Rhodium => new Color(1f, 0.4f, 0.9f),
        _ => new Color(0.55f, 1f, 0.45f),
    };

    /// <summary>What a material is for, in a tooltip.</summary>
    public static string Describe(MaterialType type) => $"{MaterialCatalog.Get(type).Name}: {Use(type)}";

    /// <summary>What a material is for, in a sentence.</summary>
    public static string Use(MaterialType type) => MaterialCatalog.Get(type).Use switch
    {
        MaterialUse.LaserAmmo => $"Tanesi {MaterialCatalog.LaserRoundsPerUnit} lazer atışını %10 güçlendirir.",
        MaterialUse.Rocket => "Tanesi bir roketi %10 güçlendirir.",
        MaterialUse.Shield => $"Tanesi kalkanı {MaterialCatalog.TimedBoostMs / 60_000} dakika %10 güçlendirir (gerçek zamanla).",
        MaterialUse.Speed => $"Tanesi hızı {MaterialCatalog.TimedBoostMs / 60_000} dakika %10 güçlendirir (gerçek zamanla).",
        _ when MaterialCatalog.Get(type).Ore => "Maden: hiçbir şeyi güçlendirmez; istasyonlarda satılır ya da üste parçaya rafine edilir.",
        _ => "Korsan hammaddesi: hiçbir şeyi güçlendirmez, 5-4'teki karakolda Enerjiye çevrilir.",
    };

    private void FitColumns()
    {
        foreach (var hold in new[] { _ship, _pet })
        {
            if (hold is null) continue;
            var width = hold.Grid.GetParentControl()?.Size.X ?? 0f;
            if (width < 1) width = (Size.X - 100) / (_pet.Panel.Visible ? 2 : 1);
            hold.Grid.Columns = Math.Max(1, (int)((width + Gap) / (MaterialCell.CellSize + Gap)));
        }
    }

    private static int CountIn(HangarState state, Hold hold, MaterialType type) =>
        hold.IsPet ? state.PetMaterialCount(type) : state.MaterialCount(type);

    /// <summary>Whether materials can pass now: with a pet, put away or out next to the ship.</summary>
    private bool CanPass(HangarState state) => state.ActivePet is not null && _petNear();

    private Hold Other(Hold hold) => hold.IsPet ? _ship : _pet;

    /// <summary>
    /// Moves <paramref name="materials"/> (in that order) out of <paramref name="from"/> into the other hold, each
    /// whole, as far as there is room: one command each, so the server takes them in order.
    /// </summary>
    private void Move(Hold from, IEnumerable<MaterialType> materials)
    {
        if (_hangar?.State is not { } state || !CanPass(state)) return;
        var toPet = !from.IsPet;
        long room = toPet ? state.PetCargoRoom : state.CargoRoom;
        foreach (var type in materials.Distinct())
        {
            if (room <= 0) break;
            var units = (int)Math.Min(CountIn(state, from, type), room);
            if (units <= 0) continue;
            _hangar.Send(Shared.Protocol.HangarActionType.PetTransfer, (int)type, units, toPet ? 1 : 0);
            room -= units;
        }
        from.Picked.Clear();
        from.Anchor = null;
        ShowPicked(from);
    }

    /// <summary>"▸"/"◂": everything in the hold, the picked materials first.</summary>
    private void MoveAll(bool toPet)
    {
        if (_hangar?.State is not { } state) return;
        var from = toPet ? _ship : _pet;
        var all = MaterialCatalog.All.Where(type => CountIn(state, from, type) > 0);
        Move(from, from.Picked.Concat(all).ToList());
    }

    private bool CanDrop(Variant data, Hold into) =>
        MaterialCell.DraggedFromHold(data) is { } dragged && dragged.FromPet != into.IsPet
        && _hangar?.State is { } state && CanPass(state);

    private void Drop(Variant data, Hold into)
    {
        if (MaterialCell.DraggedFromHold(data) is not { } dragged || dragged.FromPet == into.IsPet) return;
        Move(Other(into), dragged.Materials);
    }

    /// <summary>
    /// Picks materials like a file list, within one hold: a plain press picks one, Ctrl adds or drops one, Shift
    /// picks the range from the last one picked. Picking in one hold drops the picks of the other.
    /// </summary>
    private void OnCellPressed(Hold hold, MaterialCell cell)
    {
        var other = Other(hold);
        if (other.Picked.Count > 0)
        {
            other.Picked.Clear();
            other.Anchor = null;
            ShowPicked(other);
        }
        hold.CollapseTo = null;
        var type = cell.Material;
        var order = hold.Cells.Keys.ToList();
        if (cell.ShiftHeld && hold.Anchor is { } anchor && order.IndexOf(anchor) is var from and >= 0)
        {
            var to = order.IndexOf(type);
            if (!cell.CtrlHeld) hold.Picked.Clear();
            foreach (var picked in order.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1))
                if (!hold.Picked.Contains(picked)) hold.Picked.Add(picked);
        }
        else if (cell.CtrlHeld)
        {
            if (!hold.Picked.Remove(type)) hold.Picked.Add(type);
            hold.Anchor = type;
        }
        else if (hold.Picked.Count > 1 && hold.Picked.Contains(type))
            hold.CollapseTo = type; // perhaps the start of dragging them all
        else
        {
            hold.Picked.Clear();
            hold.Picked.Add(type);
            hold.Anchor = type;
        }
        ShowPicked(hold);
    }

    private void OnCellReleased(Hold hold, MaterialCell cell)
    {
        if (hold.CollapseTo != cell.Material) return;
        hold.CollapseTo = null;
        hold.Picked.Clear();
        hold.Picked.Add(cell.Material);
        hold.Anchor = cell.Material;
        ShowPicked(hold);
    }

    private static void ShowPicked(Hold hold)
    {
        foreach (var (type, cell) in hold.Cells) cell.Selected = hold.Picked.Contains(type);
    }

    /// <summary>A drag carries the picked materials of its hold if it starts on one of them, else just its own.</summary>
    private static IReadOnlyList<MaterialType> DragMaterials(Hold hold, MaterialCell cell) =>
        hold.Picked.Contains(cell.Material) ? hold.Picked.ToList() : [cell.Material];

    /// <summary>A hold's bar and boxes: the boxes follow what it holds.</summary>
    private void RefreshHold(HangarState state, Hold hold)
    {
        var held = hold.IsPet ? state.PetMaterialsHeld : state.MaterialsHeld;
        var capacity = hold.IsPet ? state.PetCargoCapacity : state.CargoCapacity;
        UiKit.SetBar(hold.Bar, held, Math.Max(1, capacity));
        hold.BarText.Text = $"{held:N0} / {capacity:N0}";
        hold.Bar.Modulate = held >= capacity ? UiStyle.Bad : Colors.White;

        var shown = MaterialCatalog.All.Where(type => CountIn(state, hold, type) > 0).ToList();
        if (!shown.SequenceEqual(hold.Cells.Keys))
        {
            UiKit.Clear(hold.Grid);
            hold.Cells.Clear();
            hold.Picked.RemoveAll(type => !shown.Contains(type));
            if (hold.Anchor is { } anchor && !shown.Contains(anchor)) hold.Anchor = null;
            foreach (var type in shown)
            {
                var cell = MaterialCell.Create(type);
                cell.Selectable = true;
                cell.InPetHold = hold.IsPet;
                cell.MouseDefaultCursorShape = CursorShape.PointingHand;
                cell.Pressed += c => OnCellPressed(hold, c);
                cell.Released += c => OnCellReleased(hold, c);
                cell.DoublePressed += c => Move(hold, [c.Material]);
                cell.DragMaterials = c => DragMaterials(hold, c);
                cell.CanAccept = data => CanDrop(data, hold);
                cell.Accept = data => Drop(data, hold);
                hold.Grid.AddChild(cell);
                hold.Cells[type] = cell;
            }
            ShowPicked(hold);
            FitColumns();
        }
        foreach (var (type, cell) in hold.Cells)
        {
            cell.Count = CountIn(state, hold, type);
            cell.QueueRedraw();
        }
        hold.Empty.Visible = shown.Count == 0;
    }

    private void Refresh()
    {
        if (!Visible || _hangar?.State is not { } state) return;
        RefreshHold(state, _ship);
        var hasPet = state.ActivePet is not null;
        if (_pet.Panel.Visible != hasPet)
        {
            _pet.Panel.Visible = hasPet;
            _middle.Visible = hasPet;
            CallDeferred(MethodName.FitColumns);
        }
        if (hasPet)
        {
            RefreshHold(state, _pet);
            var pass = CanPass(state);
            var why = pass ? "" : $"Aktarmak için dışarıdaki petin en fazla {PetCatalog.TransferRange:0} m yakınında olmalısın.";
            _toPet.Disabled = !pass || state.MaterialsHeld == 0 || state.PetCargoRoom == 0;
            _toShip.Disabled = !pass || state.PetMaterialsHeld == 0 || state.CargoRoom == 0;
            _toPet.TooltipText = why != "" ? why : state.PetCargoRoom == 0 ? "Pet deposu dolu."
                : "Gemideki bütün hammaddeleri pete aktarır (önce seçilenler).";
            _toShip.TooltipText = why != "" ? why : state.CargoRoom == 0 ? "Geminin deposu dolu."
                : "Petteki bütün hammaddeleri gemiye aktarır (önce seçilenler).";
        }
        _trade.Visible = _atStation() && HangarRules.HeldMaterials(state).Any();
        if (_trade.Visible) _trade.Refresh();
    }
}
