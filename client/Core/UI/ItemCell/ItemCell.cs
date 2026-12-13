using System;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One square of an item grid (the inventory, or a slot of the active ship): the item's icon in its tier's color,
/// its short name and upgrade level, or an empty slot. A press selects it (<see cref="Pressed"/>), a double press
/// fits or removes it (<see cref="DoublePressed"/>). Items can be dragged onto another grid; the owner decides with
/// <see cref="CanAccept"/> what a cell takes and does the move in <see cref="Accepted"/>.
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
    /// <summary>A short mark in the top left corner (the inventory shows "K1" on an item in the other configuration).</summary>
    public string Note { get; set; } = "";
    /// <summary>Whether the item may be dragged out (the hangar works only at the station).</summary>
    public bool DragEnabled { get; set; }

    public event Action<ItemCell>? Pressed;
    public event Action<ItemCell>? DoublePressed;
    /// <summary>Whether this cell takes the dragged item (by id).</summary>
    public Func<ItemCell, int, bool>? CanAccept { get; set; }
    public Action<ItemCell, int>? Accepted { get; set; }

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
        if (Note.Length > 0)
            DrawString(font, new Vector2(4, 13), Note, HorizontalAlignment.Left, -1, 10, UiStyle.Accent);
        if (Item.Level > 0)
            DrawString(font, new Vector2(4, 13), $"+{Item.Level}", HorizontalAlignment.Right, Size.X - 8, 11, UiStyle.Amber);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button) return;
        if (button.DoubleClick) DoublePressed?.Invoke(this);
        else Pressed?.Invoke(this);
        AcceptEvent();
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (Item is null || !DragEnabled) return default;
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
        SetDragPreview(holder);
        return new Godot.Collections.Dictionary { ["item"] = Item.Id, ["zone"] = (int)Zone };
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        DraggedItem(data) is { } id && CanAccept?.Invoke(this, id) == true;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (DraggedItem(data) is { } id) Accepted?.Invoke(this, id);
    }

    /// <summary>The item id in drag data made by <see cref="_GetDragData"/>, if it is such data.</summary>
    private static int? DraggedItem(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("item")
            ? dict["item"].AsInt32()
            : null;
}
