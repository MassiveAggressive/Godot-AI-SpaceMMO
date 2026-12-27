using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;

namespace SpaceMMO.Client.UI;

/// <summary>
/// A pane of <see cref="ItemCell"/>s in a window, what is on a ship (<see cref="EquipmentPane"/>) or what is kept in a place
/// (<see cref="InventoryView"/>): a header, the cells in a list that scrolls, and at the bottom what is picked, with its
/// buttons. Things are dragged between the panes (let go anywhere on the other one), double pressed, or picked and moved
/// with a button. The window that shows it calls <see cref="Opened"/>.
/// <para>
/// A press picks one thing (and drops what was picked), Ctrl one more, Shift every thing like it (same model; picked when
/// the button comes up); Shift and a drag draws a box that picks everything it touches (with Ctrl too, in addition to
/// those picked). What is picked moves together: dragged, or with a double press on one of them.
/// </para>
/// A ship's equipment changes only at a base station (the server checks again); the refusals show at the bottom of the
/// pane that asked.
/// </summary>
public abstract partial class CellPane : VBoxContainer
{
    /// <summary>A press must move this far (px) to draw a box rather than be a click.</summary>
    private const float BoxThreshold = 5f;
    /// <summary>A double press within this (ms) of a press that collapsed the picked group acts on the whole group.</summary>
    private const ulong GroupDoublePressMs = 600;
    protected const int Gap = 4;

    protected HangarDesk Desk { get; private set; } = null!;
    /// <summary>What scrolls: the sections of cells.</summary>
    protected VBoxContainer Sections { get; private set; } = null!;
    /// <summary>Whether the last build was at a base station, where the ship's equipment can be changed.</summary>
    protected bool ShownDocked { get; private set; }

    private ScrollContainer _scroll = null!;
    private int _shownVersion = -1;
    /// <summary>The sections the player folded (by title): they stay so when the window is built again.</summary>
    private readonly HashSet<string> _folded = new();

    private Label _name = null!;
    private Label _info = null!;
    private Button _moveButton = null!;
    private Button _sellButton = null!;
    private Label _message = null!;
    private Panel _box = null!;

    /// <summary>What is picked, in the order picked (<see cref="ItemCell.Key"/>).</summary>
    private readonly List<int> _picked = new();
    /// <summary>A press with Shift on this cell: picks everything like it when the button comes up, unless a box was drawn.</summary>
    private ItemCell? _shiftPress;
    /// <summary>A plain press on one of several picked: picks it alone when released without a drag.</summary>
    private int? _collapseTo;
    /// <summary>What was picked before a press collapsed it to one, and when: a double press brings it back.</summary>
    private List<int> _collapsedFrom = new();
    private ulong _collapsedAtMs;
    private Vector2? _boxFrom;
    private Vector2 _pointer;
    /// <summary>Where the pointer is, in this window's canvas.</summary>
    protected Vector2 Pointer => _pointer;
    private List<int> _boxBase = new();

    /// <summary>It was built again (what is owned, in reach or fitted changed).</summary>
    public event Action<HangarState>? Filled;

    /// <summary>The hangar whose things it shows (the pilot's; that of the fitting tried out in some panes).</summary>
    protected virtual HangarState? Shown => Desk.State;
    /// <summary>Whether what is on a ship can be changed now.</summary>
    protected virtual bool CanChange => Desk.Docked;
    /// <summary>Whether it shows a fitting tried out, not things the pilot has: they stay in the equipment window and are not sold.</summary>
    protected virtual bool IsTrial => false;

    /// <summary>What is above the cells.</summary>
    protected abstract Control BuildHeader();
    protected abstract void Fill(HangarState state);
    /// <summary>The pane's own move, of its button: onto the ship or off it. Returns a refusal, if any.</summary>
    protected abstract string Move(IReadOnlyCollection<int> keys);
    /// <summary>What a double press does.</summary>
    protected virtual string DoublePress(IReadOnlyCollection<int> keys) => Move(keys);
    protected abstract string MoveText { get; }
    /// <summary>Which of these the button can move now.</summary>
    protected abstract List<int> Movable(IReadOnlyList<int> keys);
    /// <summary>Whether a drag may end here: on a cell's <see cref="ItemCell.Place"/>, or <see cref="LoadoutRules.Anywhere"/>.</summary>
    protected abstract bool Takes(int place, CellDrag drag);
    protected abstract string Drop(int place, CellDrag drag);
    /// <summary>Whether cells can be dragged out now.</summary>
    protected virtual bool CanDrag => ShownDocked;
    /// <summary>Where a drag from here says its things are.</summary>
    protected virtual Place From => default;
    /// <summary>What shows of the hangar changed without its <see cref="Economy.PlayerHangar.Version"/> changing (goods collected).</summary>
    protected virtual bool IsStale(HangarState state) => false;
    /// <summary>More of the bottom: buttons and texts of the pane's own.</summary>
    protected virtual void FillMore(HangarState state) { }
    /// <summary>What the bottom says while nothing is picked.</summary>
    protected abstract string Hint { get; }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddChild(BuildHeader());
        Sections = UiKit.Column(10);
        _scroll = UiKit.Scroll(Sections);
        // Its room is kept while there is nothing to scroll, so the cells do not jump.
        _scroll.VerticalScrollMode = ScrollContainer.ScrollMode.Reserve;
        AddChild(_scroll);
        AddChild(new HSeparator());
        AddChild(BuildDetail());

        // A refusal floats over the bottom of the window while there is one: it takes no room.
        _message = UiKit.Label("", 13, UiStyle.Bad);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.MouseFilter = MouseFilterEnum.Ignore;
        _message.TopLevel = true;
        _message.Visible = false;
        _message.AddThemeStyleboxOverride("normal", UiStyle.Floating(12, 6, UiStyle.Bad with { A = 0.7f }));
        AddChild(_message);

        // The box drawn to pick things, over everything, letting the mouse through.
        _box = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = false, TopLevel = true };
        _box.AddThemeStyleboxOverride("panel", UiStyle.Box(UiStyle.Accent with { A = 0.12f }, UiStyle.Accent with { A = 0.8f }));
        AddChild(_box);
    }

    public virtual void Setup(HangarDesk desk)
    {
        Desk = desk;
        Desk.Hangar.Changed += OnHangarChanged;
        Desk.Hangar.Refused += ShowMessage;
        Desk.Selling.Refused += ShowMessage;
        Desk.ShipChanged += OnShipChanged;
        Desk.TrialChanged += Refresh;
    }

    public override void _ExitTree()
    {
        if (Desk is null) return;
        Desk.Hangar.Changed -= OnHangarChanged;
        Desk.Hangar.Refused -= ShowMessage;
        Desk.Selling.Refused -= ShowMessage;
        Desk.ShipChanged -= OnShipChanged;
        Desk.TrialChanged -= Refresh;
    }

    /// <summary>The window was opened.</summary>
    public virtual void Opened()
    {
        _message.Text = "";
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree() && Desk is not null && CanChange != ShownDocked) Refresh();
        PlaceMessage();
    }

    private void OnShipChanged()
    {
        _picked.Clear();
        _message.Text = "";
        Refresh();
    }

    /// <summary>
    /// Built again only when what the pilot owns or may use changed: building takes milliseconds, and in a fight the
    /// hangar changes with every shot and reward. Otherwise only the text at the bottom is written again (it has the
    /// mastery's experience).
    /// </summary>
    private void OnHangarChanged()
    {
        if (!IsVisibleInTree()) return;
        if (Shown is not { } state || Desk.Hangar.Version != _shownVersion || IsStale(state)) Refresh();
        else FillDetail(state);
    }

    protected void Refresh()
    {
        if (!IsVisibleInTree() || Desk is null || Shown is not { } state) return;
        ShownDocked = CanChange;
        _shownVersion = Desk.Hangar.Version;
        UiKit.Clear(Sections);
        Fill(state);
        var there = Cells().Select(cell => cell.Key).ToHashSet();
        _picked.RemoveAll(key => !there.Contains(key));
        foreach (var cell in Cells()) cell.Selected = _picked.Contains(cell.Key);
        FillDetail(state);
        ForwardDrops(this);
        Filled?.Invoke(state);
    }

    // ---- Building ----

    private Control BuildDetail()
    {
        var detail = UiKit.Column(2);
        detail.CustomMinimumSize = new Vector2(0, 66);
        var top = UiKit.Row(6);
        _name = UiKit.Label("", 14, UiStyle.Heading);
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name.ClipText = true;
        top.AddChild(_name);
        _moveButton = UiKit.Button(MoveText, () => Command(() => Move(_picked.ToList())), 26);
        _sellButton = UiKit.Button("Sat", () =>
        {
            Desk.Speaker = this;
            Desk.Selling.Ask(_picked);
        }, 26);
        foreach (var button in new[] { _moveButton, _sellButton })
        {
            button.AddThemeFontSizeOverride("font_size", 13);
            top.AddChild(button);
        }
        BuildButtons(top);
        detail.AddChild(top);
        _info = UiKit.Label("", 12, UiStyle.TextDim, wrap: true);
        _info.VerticalAlignment = VerticalAlignment.Top;
        _info.MaxLinesVisible = 2;
        detail.AddChild(_info);
        return detail;
    }

    /// <summary>Adds the pane's own buttons to those at the bottom.</summary>
    protected virtual void BuildButtons(HBoxContainer row) { }

    /// <summary>
    /// Adds a section that folds when its title is pressed: <paramref name="title"/> with <paramref name="note"/> after it,
    /// over <paramref name="content"/>.
    /// </summary>
    protected FoldableContainer AddSection(string title, string note, Control content)
    {
        var section = new FoldableContainer { Title = note.Length > 0 ? $"{title}  ({note})" : title, Folded = _folded.Contains(title) };
        section.FoldingChanged += folded =>
        {
            if (folded) _folded.Add(title);
            else _folded.Remove(title);
        };
        section.AddChild(content);
        Sections.AddChild(section);
        return section;
    }

    /// <summary>Squares side by side, as many to a row as fit.</summary>
    protected static HFlowContainer Flow()
    {
        var flow = new HFlowContainer { MouseFilter = MouseFilterEnum.Pass };
        flow.AddThemeConstantOverride("h_separation", Gap);
        flow.AddThemeConstantOverride("v_separation", Gap);
        return flow;
    }

    /// <summary>The squares grow a little so that a full row reaches the right edge, however wide the window is.</summary>
    protected void FitCells()
    {
        var width = Sections.Size.X;
        if (width < ItemCell.CellSize) return;
        var columns = Mathf.FloorToInt((width + Gap) / (ItemCell.CellSize + Gap));
        var side = Mathf.Floor((width + Gap) / columns) - Gap;
        foreach (var cell in CellsIn(Sections)) cell.CustomMinimumSize = new Vector2(side, side);
    }

    /// <summary>Strongest first, by what the item adds.</summary>
    protected static IEnumerable<OwnedItem> Strongest(IEnumerable<OwnedItem> items) => items.OrderByDescending(item =>
    {
        var stats = ItemCatalog.Get(item.Type);
        var rocketsPerMinute = stats.ReloadMs > 0 ? 60_000f / stats.ReloadMs : 0f;
        return stats.DamageMin + stats.DamageMax + rocketsPerMinute + stats.Yield;
    });

    /// <summary>The items' sections, in the order shown.</summary>
    protected static readonly ItemCategory[] Categories =
        [ItemCategory.Laser, ItemCategory.RocketLauncher, ItemCategory.MiningLaser, ItemCategory.CrystalCutter];

    protected static string CategoryName(ItemCategory category) => category switch
    {
        ItemCategory.Laser => "Lazerler",
        ItemCategory.RocketLauncher => "Roketatarlar",
        ItemCategory.MiningLaser => "Maden lazerleri",
        ItemCategory.CrystalCutter => "Kristal kesiciler",
        _ => category.ToString(),
    };

    /// <summary>Adds a cell and connects it to the window.</summary>
    protected ItemCell Add(Container grid, ItemCell cell)
    {
        cell.DragEnabled = CanDrag;
        cell.From = From;
        cell.Trial = IsTrial;
        cell.Pressed += OnCellPressed;
        cell.Released += OnCellReleased;
        cell.DoublePressed += OnCellDoublePressed;
        cell.DragKeys = DraggedWith;
        cell.CanAccept = (at, drag) => Takes(at.Place, drag);
        cell.Accepted = (at, drag) => Dropped(at.Place, drag);
        grid.AddChild(cell);
        return cell;
    }

    /// <summary>A button that changes the ship: only at a base station, which it says itself.</summary>
    protected Button ChangeButton(string text, string tooltip, Action pressed)
    {
        var button = SmallButton(text, () => Command(() =>
        {
            pressed();
            return "";
        }));
        button.Disabled = !ShownDocked;
        button.TooltipText = ShownDocked ? tooltip : "Yalnızca üs istasyonunda.";
        return button;
    }

    protected static Button SmallButton(string text, Action pressed)
    {
        var button = UiKit.Button(text, pressed, 24);
        button.AddThemeFontSizeOverride("font_size", 12);
        return button;
    }

    /// <summary>Things let go anywhere on the pane count, not only on a cell.</summary>
    private void ForwardDrops(Control root)
    {
        if (root is ItemCell || TakesDropsItself(root)) return; // cells handle drops themselves
        root.SetDragForwarding(
            Callable.From((Vector2 _) => default(Variant)),
            Callable.From((Vector2 _, Variant data) => ItemCell.Dragged(data) is { } dragged && Takes(LoadoutRules.Anywhere, dragged)),
            Callable.From((Vector2 _, Variant data) =>
            {
                if (ItemCell.Dragged(data) is { } dragged) Dropped(LoadoutRules.Anywhere, dragged);
            }));
        foreach (var child in root.GetChildren())
            if (child is Control control) ForwardDrops(control);
    }

    /// <summary>Whether a control of the header takes drops of its own.</summary>
    protected virtual bool TakesDropsItself(Control control) => false;

    // ---- Commands and messages ----

    protected void Command(Func<string> command)
    {
        Desk.Speaker = this;
        _message.Text = "";
        _message.Text = command();
    }

    private void Dropped(int place, CellDrag drag)
    {
        _collapseTo = null;
        Command(() => Drop(place, drag));
    }

    private void ShowMessage(string message)
    {
        if (IsVisibleInTree() && Desk.Speaker == this) _message.Text = message;
    }

    /// <summary>The message box, while there is a message: centered near the pane's bottom edge.</summary>
    private void PlaceMessage()
    {
        _message.Visible = IsVisibleInTree() && _message.Text.Length > 0;
        if (!_message.Visible) return;
        _message.ResetSize();
        var size = _message.GetCombinedMinimumSize();
        var rect = GetGlobalRect();
        _message.Size = size;
        _message.GlobalPosition = new Vector2(rect.Position.X + (rect.Size.X - size.X) / 2f, rect.End.Y - size.Y - 10f);
    }

    // ---- What is picked ----

    private void FillDetail(HangarState state)
    {
        (_name.Text, _info.Text) = Describe(state);
        _info.TooltipText = _info.Text;
        var movable = _picked.Count > 0 ? Movable(_picked).Count : 0;
        _moveButton.Visible = movable > 0;
        _moveButton.Text = movable > 1 ? $"{MoveText} ({movable})" : MoveText;
        _moveButton.Disabled = !ShownDocked;
        _moveButton.TooltipText = ShownDocked ? "" : "Yalnızca üs istasyonunda.";
        var sold = SellPrompt.Sellable(state, _picked).Count;
        _sellButton.Visible = sold > 0 && state.Station != 0 && !IsTrial;
        _sellButton.Text = sold > 1 ? $"Sat ({sold})" : "Sat";
        FillMore(state);
    }

    /// <summary>What is picked, in the order picked.</summary>
    protected IReadOnlyList<int> Picked => _picked;

    protected void PickAll()
    {
        _picked.Clear();
        _picked.AddRange(Cells().Select(cell => cell.Key));
        ShowPicked();
    }

    private (string Name, string Info) Describe(HangarState state)
    {
        if (_picked.Count == 0) return ("", Hint);
        var items = _picked.Select(state.FindItem).OfType<OwnedItem>().ToList();
        if (_picked.Count > 1)
            return ($"{_picked.Count} eşya seçili", items.Count == 0 ? ""
                : $"Silahların toplam gücü {items.Sum(i => ItemCatalog.Get(i.Type).Power)}, CPU'su {items.Sum(i => ItemCatalog.Get(i.Type).Cpu)}");

        var key = _picked[0];
        var ship = Desk.Ship(state);
        if (ItemCell.MaterialOf(key) is { } material)
            return (MaterialCatalog.Get(material).Name, $"{MaterialCell.Use(material)}\n{MaterialCell.PriceText(material)}");
        if (ItemCell.AmmoOf(key) is { } ammo)
            return (AmmoCatalog.Get(ammo).Name, WithLock(state, Requirements.For(ammo), ItemCell.AmmoText(ammo)));
        if (ItemCell.PartOf(key) is { } part) return (RefineCatalog.Get(part).Name, ItemCell.PartText);
        if (state.FindBlueprint(key) is { } plan) return (IndustryPlansPanel.PlanName(plan), ItemCell.BlueprintText(plan));
        if (LoadoutRules.ModuleOf(key) is not PetModule.None and var module)
            return (PetCatalog.ModuleName(module), WithLock(state, Requirements.For(module), PetCatalog.ModuleText(module)));
        if (items.Count == 1)
        {
            var item = items[0];
            var stats = ItemCatalog.Get(item.Type);
            var effect = $"{ItemEffect(stats, Mastery.Level(state.Skills, item.Type))} · güç {stats.Power}, CPU {stats.Cpu}";
            var more = item.IsIn(ship) && state.CanUse(item.Type) && !Fitting.Of(state, ship).IsOnline(item)
                ? "Kapalı: geminin gücü ya da CPU'su yetmiyor"
                : UiKit.MasteryText(state.Skills, item.Type);
            return (stats.Name, WithLock(state, Requirements.For(item.Type), effect, more));
        }
        if (state.FindDrone(key) is { } drone)
        {
            var stats = DroneCatalog.Get(drone.Type);
            var where = !state.DronesOf(ship).Contains(drone) ? ""
                : state.FlyingDronesOf(ship).Contains(drone) ? "Gemiyle birlikte uçar."
                : $"Uçmaz: Dron Kontrolü yeteneğinle en fazla {Requirements.DroneLimit(state.Skills)} dron birlikte uçar.";
            return ($"{stats.Name} dronu", WithLock(state, Requirements.For(drone.Type), $"{stats.Slots} lazer slotu", where));
        }
        return state.FindPet(key) is { } pet
            ? ($"{PetCatalog.Name}, seviye {state.PetLevel}", WithLock(state, Requirements.Pet, ItemCell.PetText(pet)))
            : ("", "");
    }

    private static string WithLock(HangarState state, IReadOnlyList<Requirement> needs, string text, string more = "")
    {
        var second = UiKit.LockText(state.Skills, needs) ?? more;
        return second.Length == 0 ? text : $"{text}\n{second}";
    }

    /// <summary>What an item adds, at the mastery <paramref name="level"/> of its model.</summary>
    private static string ItemEffect(ItemStats item, int level)
    {
        var factor = Mastery.FactorAt(level);
        return item.Category switch
        {
            ItemCategory.Laser => $"{Math.Round(item.DamageMin * factor)}-{Math.Round(item.DamageMax * factor)} hasar",
            ItemCategory.RocketLauncher => $"{item.ReloadMs / 1000f:0.#} sn'de dolar, bir güdümlü roket" +
                                           (level > 0 ? $"; roket hasarı +%{(factor - 1f) * 100:0}" : ""),
            ItemCategory.MiningLaser or ItemCategory.CrystalCutter =>
                $"döngüde {item.Yield * factor:0.#} birim ({(item.Category == ItemCategory.MiningLaser ? "kristalde" : "madende")} yarısı)",
            _ => "",
        };
    }

    /// <summary>The filled cells of the window, in the order shown.</summary>
    private IEnumerable<ItemCell> Cells() => CellsIn(Sections).Where(cell => cell.IsFilled);

    protected static IEnumerable<ItemCell> CellsIn(Node node) =>
        node.GetChildren().SelectMany(child => child is ItemCell cell ? [cell] : CellsIn(child));

    private void ShowPicked()
    {
        foreach (var cell in Cells()) cell.Selected = _picked.Contains(cell.Key);
        if (Shown is { } state) FillDetail(state);
    }

    private void PickOnly(int key)
    {
        _collapseTo = null;
        _picked.Clear();
        _picked.Add(key);
    }

    /// <summary>
    /// A plain press picks one (dropping the others), Ctrl adds or drops one; Shift waits for the release (see
    /// <see cref="_Input"/>: a drag draws a box instead). A plain press on one of several picked waits for the release
    /// too: it may start dragging them all or be the first of a double press.
    /// </summary>
    private void OnCellPressed(ItemCell cell)
    {
        _collapseTo = null;
        if (cell.ShiftHeld)
        {
            _shiftPress = cell;
            return;
        }
        if (!cell.IsFilled)
        {
            if (cell.CtrlHeld) return;
            _picked.Clear();
        }
        else if (cell.CtrlHeld)
        {
            if (!_picked.Remove(cell.Key)) _picked.Add(cell.Key);
        }
        else if (_picked.Count > 1 && _picked.Contains(cell.Key))
            _collapseTo = cell.Key;
        else
            PickOnly(cell.Key);
        ShowPicked();
    }

    /// <summary>Shift and a press let go without a box: every thing like this one.</summary>
    private void PickAlike(ItemCell cell)
    {
        if (!cell.CtrlHeld) _picked.Clear();
        if (cell.IsFilled)
            foreach (var like in Cells().Where(other => other.Kind == cell.Kind))
                if (!_picked.Contains(like.Key)) _picked.Add(like.Key);
        ShowPicked();
    }

    private void OnCellReleased(ItemCell cell)
    {
        if (_collapseTo is not { } key || cell.Key != key) return;
        // Kept a moment: the press may be the first of a double press on the whole group.
        _collapsedFrom = _picked.ToList();
        _collapsedAtMs = Time.GetTicksMsec();
        PickOnly(key);
        ShowPicked();
    }

    /// <summary>A drag carries what is picked if it starts on one of them, else just its own.</summary>
    private IReadOnlyList<int> DraggedWith(ItemCell cell) =>
        _picked.Contains(cell.Key) ? Cells().Select(other => other.Key).Where(_picked.Contains).ToList() : [cell.Key];

    /// <summary>A double press moves what it is on, or, on one of several picked, all of them.</summary>
    private void OnCellDoublePressed(ItemCell cell)
    {
        if (!cell.IsFilled) return;
        if (_picked.Count <= 1 && _collapsedFrom.Count > 1 && _collapsedFrom.Contains(cell.Key)
            && Time.GetTicksMsec() - _collapsedAtMs <= GroupDoublePressMs)
        {
            _picked.Clear();
            _picked.AddRange(_collapsedFrom); // the first press of the double press only collapsed the group
        }
        else if (!_picked.Contains(cell.Key)) PickOnly(cell.Key);
        _collapsedFrom.Clear();
        ShowPicked();
        Command(() => DoublePress(_picked.ToList()));
    }

    // ---- Picking with a box ----

    /// <summary>
    /// A press with Shift on the cells (anywhere but a section's title, a button or a scroll bar) starts a box;
    /// dragging it picks everything it touches (with Ctrl, in addition to what is picked). Let go without a drag it is a
    /// press: on a thing, every thing like it.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree()) return;
        // The pointer as the event has it (not asked from the system), in this window's canvas.
        if (@event is InputEventMouse mouse) _pointer = GetCanvasTransform().AffineInverse() * mouse.Position;
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, ShiftPressed: true } press:
                StartBox(press.CtrlPressed || press.MetaPressed);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (_box.Visible) PickInBox(final: true);
                else if (_shiftPress is { } pressed && IsInstanceValid(pressed)) PickAlike(pressed);
                _shiftPress = null;
                EndBox();
                break;
            case InputEventMouseMotion when _boxFrom is { } from:
                if (!_box.Visible && _pointer.DistanceTo(from) < BoxThreshold) break;
                if (GetViewport().GuiIsDragging())
                {
                    EndBox(); // something is being dragged instead
                    break;
                }
                _box.Visible = true;
                PickInBox(final: false);
                break;
        }
    }

    private void StartBox(bool adds)
    {
        var mouse = _pointer;
        if (!_scroll.GetGlobalRect().HasPoint(mouse)) return;
        // Only on this pane (not on another one over it), and not where the press does something else: titles fold,
        // buttons press, scroll bars scroll.
        var hovered = GetViewport().GuiGetHoveredControl();
        if (hovered is null || !IsAncestorOf(hovered)) return;
        var free = hovered switch
        {
            FoldableContainer section => !section.Folded && section.GetChildCount() > 0
                                         && section.GetChild(0) is Control content
                                         && mouse.Y >= content.GetGlobalRect().Position.Y,
            BaseButton or ScrollBar => false,
            _ => true,
        };
        if (!free) return;
        _boxFrom = mouse;
        _boxBase = adds ? _picked.ToList() : new List<int>();
    }

    private void EndBox()
    {
        _boxFrom = null;
        _box.Visible = false;
    }

    /// <summary>Shows the box and picks what it touches (within the visible part of the list).</summary>
    private void PickInBox(bool final)
    {
        if (_boxFrom is not { } from) return;
        var rect = new Rect2(from, Vector2.Zero).Expand(_pointer);
        _box.Position = rect.Position;
        _box.Size = rect.Size;
        var area = _scroll.GetGlobalRect().Intersection(rect);
        _picked.Clear();
        _picked.AddRange(_boxBase);
        foreach (var cell in Cells().Where(cell => cell.IsVisibleInTree() && cell.GetGlobalRect().Intersects(area)))
            if (!_picked.Contains(cell.Key)) _picked.Add(cell.Key);
        _collapseTo = null;
        if (final) ShowPicked();
        else
            foreach (var cell in Cells()) cell.Selected = _picked.Contains(cell.Key);
    }
}
