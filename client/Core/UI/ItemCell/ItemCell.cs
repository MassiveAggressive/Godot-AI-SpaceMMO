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
/// what a cell takes and does the move in <see cref="Accepted"/>.
/// </summary>
[GlobalClass]
public partial class ItemCell : Control
{
    public const float CellSize = 56f;

    private static readonly Color Back = new(0.07f, 0.09f, 0.13f, 0.95f);
    private static readonly Color EmptyBack = new(0.04f, 0.05f, 0.07f, 0.8f);

    public OwnedItem? Item { get; private set; }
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
    /// <summary>
    /// The item is used in the other configuration of the ship shown (the hangar's inventory): drawn with a thin
    /// frame inside the cell's own.
    /// </summary>
    public bool InOtherConfig
    {
        get => _inOtherConfig;
        set
        {
            _inOtherConfig = value;
            QueueRedraw();
        }
    }

    /// <summary>The colour of the <see cref="InOtherConfig"/> frame.</summary>
    public static readonly Color OtherConfigColor = new(0.72f, 0.55f, 1f, 0.9f);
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

    private bool _hovered;
    private bool _selected;
    private bool _inOtherConfig;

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
        var border = Selected ? UiStyle.Amber : _hovered && Item is not null ? UiStyle.Accent : UiStyle.Edge with { A = 0.55f };
        DrawStyleBox(UiStyle.Box(Item is null ? EmptyBack : Back, border, Selected ? 2 : 1, 3), rect);
        if (Item is null) return;
        if (_inOtherConfig) DrawRect(rect.Grow(-3f), OtherConfigColor, filled: false, width: 1f);

        var stats = ItemCatalog.Get(Item.Type);
        var tint = UiStyle.TierColor(Item.Type);
        if (UiStyle.ItemIcon(stats.Category) is { } icon)
        {
            var side = Size.X * 0.56f;
            DrawTextureRect(icon, new Rect2(new Vector2((Size.X - side) / 2f, 6f), new Vector2(side, side)), false, tint);
        }

        var font = GetThemeDefaultFont();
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
        if (Item is null || !DragEnabled) return default;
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
        DraggedItems(data) is { } ids && CanAccept?.Invoke(this, ids) == true;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (DraggedItems(data) is { } ids) Accepted?.Invoke(this, ids);
    }

    /// <summary>The item ids in drag data made by <see cref="_GetDragData"/>, if it is such data.</summary>
    public static IReadOnlyList<int>? DraggedItems(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("items")
            ? dict["items"].AsGodotArray().Select(id => id.AsInt32()).ToList()
            : null;
}
