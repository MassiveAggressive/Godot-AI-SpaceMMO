using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One square of an item grid (the inventory, or a slot of the active ship): the item's icon in its tier's color,
/// its short name and upgrade level, or an empty slot. A press selects it (<see cref="Pressed"/>), a double press
/// fits or removes it (<see cref="DoublePressed"/>). Items can be dragged onto another grid, several at once when the
/// owner says so (<see cref="DragItems"/>: the items picked together); the owner decides with <see cref="CanAccept"/>
/// what a cell takes and does the move in <see cref="Accepted"/>. A cell may hold a pet module instead of an item
/// (<see cref="Module"/>, <see cref="CreateModule"/>): it looks the same, its drag carries the module
/// (<see cref="DraggedModule"/>), and drops other than items go to <see cref="CanAcceptOther"/> and
/// <see cref="AcceptedOther"/>. While Shift is held no drag starts (Shift and a drag draw a box in the hangar).
/// </summary>
[GlobalClass]
public partial class ItemCell : Control
{
    public const float CellSize = 56f;

    private static readonly Color Back = new(0.07f, 0.09f, 0.13f, 0.95f);
    private static readonly Color EmptyBack = new(0.04f, 0.05f, 0.07f, 0.8f);

    public OwnedItem? Item { get; private set; }
    /// <summary>The pet module in this cell (on the pet's module slots or in the inventory), if any.</summary>
    public PetModule? Module { get; private set; }
    /// <summary>Whether the cell holds something (an item or a module).</summary>
    public bool IsFilled => Item is not null || Module is not null;
    public CellZone Zone { get; private set; }
    /// <summary>The drone whose slot this is (<see cref="CellZone.Drone"/>).</summary>
    public int DroneId { get; set; }
    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            QueueRedraw();
        }
    }
    /// <summary>Whether the item may be dragged out (the hangar works only at the station).</summary>
    public bool DragEnabled { get; set; }

    public event Action<ItemCell>? Pressed;
    public event Action<ItemCell>? DoublePressed;
    /// <summary>The mouse button went up on the cell without a drag (a press may wait for it, see the hangar).</summary>
    public event Action<ItemCell>? Released;
    /// <summary>Shift and Ctrl as they were at the last press (picking a range or one more item).</summary>
    public bool ShiftHeld { get; private set; }
    public bool CtrlHeld { get; private set; }
    /// <summary>The items a drag from this cell carries (by id); just this cell's item if not set.</summary>
    public Func<ItemCell, IReadOnlyList<int>>? DragItems { get; set; }
    /// <summary>Whether this cell takes the dragged items (by id).</summary>
    public Func<ItemCell, IReadOnlyList<int>, bool>? CanAccept { get; set; }
    public Action<ItemCell, IReadOnlyList<int>>? Accepted { get; set; }
    /// <summary>Whether this cell takes dragged data that is not items (a pet module).</summary>
    public Func<Variant, bool>? CanAcceptOther { get; set; }
    public Action<Variant>? AcceptedOther { get; set; }

    /// <summary>The key of a pet module in drag data.</summary>
    public const string ModuleKey = "pet_module";

    private bool _hovered;
    private bool _selected;

    public static ItemCell Create(CellZone zone, OwnedItem? item)
    {
        var cell = new ItemCell { Zone = zone, Item = item };
        cell.CustomMinimumSize = new Vector2(CellSize, CellSize);
        cell.MouseFilter = MouseFilterEnum.Stop;
        if (item is not null)
        {
            var stats = ItemCatalog.Get(item.Type);
            cell.TooltipText = item.Level > 0 ? $"{stats.Name} +{item.Level}" : stats.Name;
            cell.MouseDefaultCursorShape = CursorShape.PointingHand;
        }
        return cell;
    }

    /// <summary>A cell holding a pet module.</summary>
    public static ItemCell CreateModule(CellZone zone, PetModule module)
    {
        var cell = Create(zone, null);
        cell.Module = module;
        cell.TooltipText = $"{PetCatalog.ModuleName(module)}\n{PetCatalog.ModuleText(module)}";
        cell.MouseDefaultCursorShape = CursorShape.PointingHand;
        return cell;
    }

    /// <summary>A pet module's color.</summary>
    public static Color ModuleTint(PetModule module) => module switch
    {
        PetModule.Defense => UiStyle.Accent,
        PetModule.Collect => UiStyle.Good,
        _ => UiStyle.Bad,
    };

    public override void _Ready()
    {
        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
    }

    private void OnMouseEntered()
    {
        _hovered = true;
        QueueRedraw();
    }

    private void OnMouseExited()
    {
        _hovered = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        var border = Selected ? UiStyle.Amber : _hovered && IsFilled ? UiStyle.Accent : UiStyle.Edge with { A = 0.55f };
        DrawStyleBox(UiStyle.Box(IsFilled ? Back : EmptyBack, border, Selected ? 2 : 1, 3), rect);
        var font = GetThemeDefaultFont();
        if (Module is { } module)
        {
            if (UiStyle.Icon("Pet") is { } petIcon)
            {
                var side = Size.X * 0.56f;
                DrawTextureRect(petIcon, new Rect2(new Vector2((Size.X - side) / 2f, 6f), new Vector2(side, side)), false,
                    ModuleTint(module));
            }
            var name = PetCatalog.ModuleName(module).Split(' ')[0];
            var size = 11;
            while (size > 8 && font.GetStringSize(name, HorizontalAlignment.Left, -1, size).X > Size.X - 6) size--;
            DrawString(font, new Vector2(3, Size.Y - 5), name, HorizontalAlignment.Center, Size.X - 6, size, UiStyle.Text);
            return;
        }
        if (Item is null) return;

        var stats = ItemCatalog.Get(Item.Type);
        var tint = UiStyle.TierColor(Item.Type);
        if (UiStyle.ItemIcon(stats.Category) is { } icon)
        {
            var side = Size.X * 0.56f;
            DrawTextureRect(icon, new Rect2(new Vector2((Size.X - side) / 2f, 6f), new Vector2(side, side)), false, tint);
        }

        var code = stats.Name.Split(' ')[0];
        DrawString(font, new Vector2(4, Size.Y - 5), code, HorizontalAlignment.Center, Size.X - 8, 11, UiStyle.Text);
        if (Item.Level > 0)
            DrawString(font, new Vector2(4, 13), $"+{Item.Level}", HorizontalAlignment.Right, Size.X - 8, 11, UiStyle.Amber);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button) return;
        if (!button.Pressed)
        {
            Released?.Invoke(this);
            return;
        }
        ShiftHeld = button.ShiftPressed;
        CtrlHeld = button.CtrlPressed || button.MetaPressed;
        if (button.DoubleClick) DoublePressed?.Invoke(this);
        else Pressed?.Invoke(this);
        AcceptEvent();
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (!DragEnabled || Input.IsKeyPressed(Key.Shift)) return default;
        if (Module is { } module)
        {
            var icon = new TextureRect
            {
                Texture = UiStyle.Icon("Pet"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Size = new Vector2(40, 40),
                Position = new Vector2(-20, -20),
                Modulate = ModuleTint(module) with { A = 0.85f },
            };
            var box = new Control();
            box.AddChild(icon);
            SetDragPreview(box);
            return new Godot.Collections.Dictionary { [ModuleKey] = (int)module };
        }
        if (Item is null) return default;
        var ids = DragItems?.Invoke(this) is { Count: > 0 } picked ? picked : [Item.Id];
        var preview = new TextureRect
        {
            Texture = UiStyle.ItemIcon(ItemCatalog.Get(Item.Type).Category),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = new Vector2(40, 40),
            Position = new Vector2(-20, -20),
            Modulate = UiStyle.TierColor(Item.Type) with { A = 0.85f },
        };
        var holder = new Control();
        holder.AddChild(preview);
        if (ids.Count > 1)
        {
            var count = new Label { Text = ids.Count.ToString(), Position = new Vector2(10, 4) };
            count.AddThemeColorOverride("font_color", UiStyle.Amber);
            count.AddThemeFontSizeOverride("font_size", 15);
            count.AddThemeConstantOverride("outline_size", 4);
            count.AddThemeColorOverride("font_outline_color", Colors.Black);
            holder.AddChild(count);
        }
        SetDragPreview(holder);
        return new Godot.Collections.Dictionary { ["items"] = new Godot.Collections.Array<int>(ids), ["zone"] = (int)Zone };
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        DraggedItems(data) is { } ids ? CanAccept?.Invoke(this, ids) == true : CanAcceptOther?.Invoke(data) == true;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (DraggedItems(data) is { } ids) Accepted?.Invoke(this, ids);
        else AcceptedOther?.Invoke(data);
    }

    /// <summary>The pet module in drag data made by <see cref="_GetDragData"/>, if it is such data.</summary>
    public static PetModule? DraggedModule(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey(ModuleKey)
            ? (PetModule)dict[ModuleKey].AsInt32()
            : null;

    /// <summary>The item ids in drag data made by <see cref="_GetDragData"/>, if it is such data.</summary>
    public static IReadOnlyList<int>? DraggedItems(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("items")
            ? dict["items"].AsGodotArray().Select(id => id.AsInt32()).ToList()
            : null;
}
