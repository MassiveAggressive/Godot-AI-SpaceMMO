using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One square of an item grid (the inventory, or a slot of the active ship): the item's icon in its tier's color,
/// its short name and the pilot's mastery of its model, or an empty slot. A press selects it (<see cref="Pressed"/>), a double press
/// fits or removes it (<see cref="DoublePressed"/>). Items can be dragged onto another grid, several at once when the
/// owner says so (<see cref="DragItems"/>: the items picked together); the owner decides with <see cref="CanAccept"/>
/// what a cell takes and does the move in <see cref="Accepted"/>. A cell may hold a pet module instead of an item
/// (<see cref="Module"/>, <see cref="CreateModule"/>): it looks the same and moves the same way. Drags carry keys
/// (<see cref="Key"/>): an item's id, or a module as <see cref="ModuleKey"/> (negative), so items and modules can
/// be dragged together. An item the ship's power or CPU does not feed is <see cref="Offline"/>: faint, in a red frame.
/// While Shift is held no drag starts (Shift and a drag draw a box in the hangar).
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
    /// <summary>What the cell holds as one number: the item's id, a module's <see cref="ModuleKey"/>, 0 when empty.</summary>
    public int Key => Item?.Id ?? (Module is { } module ? ModuleKey(module) : 0);

    /// <summary>A pet module as a key (negative, so it never meets an item id).</summary>
    public static int ModuleKey(PetModule module) => -(int)module;

    /// <summary>The module a key stands for, if it stands for one.</summary>
    public static PetModule? ModuleOf(int key) => key < 0 ? (PetModule)(-key) : null;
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
    /// <summary>The pilot's mastery of the item's model (shown in the corner from level 1).</summary>
    public int Mastery { get; set; }
    /// <summary>What the pilot's skills lack for it (null: it may be used); drawn dim with a padlock.</summary>
    public string? LockText
    {
        get => _lockText;
        set
        {
            _lockText = value;
            if (value is not null) TooltipText += $"\n{value}";
            QueueRedraw();
        }
    }
    /// <summary>Fitted, but the ship's power or CPU does not feed it (<see cref="Fitting"/>): it does nothing until other items come off.</summary>
    public bool Offline
    {
        get => _offline;
        set
        {
            _offline = value;
            if (value) TooltipText += "\nKapalı: geminin gücü ya da CPU'su yetmiyor. Açmak için başka bir eşyayı çıkar.";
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
    /// <summary>What a drag from this cell carries (by <see cref="Key"/>); just this cell's if not set.</summary>
    public Func<ItemCell, IReadOnlyList<int>>? DragItems { get; set; }
    /// <summary>Whether this cell takes the dragged items and modules (by <see cref="Key"/>).</summary>
    public Func<ItemCell, IReadOnlyList<int>, bool>? CanAccept { get; set; }
    public Action<ItemCell, IReadOnlyList<int>>? Accepted { get; set; }

    private bool _hovered;
    private bool _selected;
    private string? _lockText;
    private bool _offline;

    public static ItemCell Create(CellZone zone, OwnedItem? item)
    {
        var cell = new ItemCell { Zone = zone, Item = item };
        cell.CustomMinimumSize = new Vector2(CellSize, CellSize);
        cell.MouseFilter = MouseFilterEnum.Stop;
        if (item is not null)
        {
            var stats = ItemCatalog.Get(item.Type);
            cell.TooltipText = $"{stats.Name}\nGüç {stats.Power}, CPU {stats.Cpu}";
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
        var border = Selected ? UiStyle.Amber : _hovered && IsFilled ? UiStyle.Accent
            : Offline ? UiStyle.Bad with { A = 0.8f } : UiStyle.Edge with { A = 0.55f };
        DrawStyleBox(UiStyle.Box(IsFilled ? Back : EmptyBack, border, Selected ? 2 : 1, 3), rect);
        var font = GetThemeDefaultFont();
        DrawContent(font);
        if (LockText is null) return;
        DrawRect(rect.Grow(-1), EmptyBack with { A = 0.6f });
        if (UiStyle.Icon("Lock") is { } padlock) DrawTextureRect(padlock, new Rect2(4, 4, 14, 14), false, UiStyle.Text);
    }

    private void DrawContent(Font font)
    {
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
        if (Offline) tint = tint with { A = 0.3f };
        if (UiStyle.ItemIcon(stats.Category) is { } icon)
        {
            var side = Size.X * 0.56f;
            DrawTextureRect(icon, new Rect2(new Vector2((Size.X - side) / 2f, 6f), new Vector2(side, side)), false, tint);
        }

        var code = stats.Name.Split(' ')[0];
        DrawString(font, new Vector2(4, Size.Y - 5), code, HorizontalAlignment.Center, Size.X - 8, 11, Offline ? UiStyle.TextDim : UiStyle.Text);
        if (Mastery > 0)
            DrawString(font, new Vector2(4, 13), $"{Mastery}", HorizontalAlignment.Right, Size.X - 8, 11, UiStyle.Amber);
        if (Offline) DrawString(font, new Vector2(4, 13), "KAPALI", HorizontalAlignment.Left, Size.X - 8, 9, UiStyle.Bad);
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
        if (!DragEnabled || !IsFilled || Input.IsKeyPressed(Godot.Key.Shift)) return default;
        var keys = DragItems?.Invoke(this) is { Count: > 0 } picked ? picked : [Key];
        var preview = new TextureRect
        {
            Texture = Module is not null ? UiStyle.Icon("Pet") : UiStyle.ItemIcon(ItemCatalog.Get(Item!.Type).Category),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = new Vector2(40, 40),
            Position = new Vector2(-20, -20),
            Modulate = (Module is { } module ? ModuleTint(module) : UiStyle.TierColor(Item!.Type)) with { A = 0.85f },
        };
        var holder = new Control();
        holder.AddChild(preview);
        if (keys.Count > 1)
        {
            var count = new Label { Text = keys.Count.ToString(), Position = new Vector2(10, 4) };
            count.AddThemeColorOverride("font_color", UiStyle.Amber);
            count.AddThemeFontSizeOverride("font_size", 15);
            count.AddThemeConstantOverride("outline_size", 4);
            count.AddThemeColorOverride("font_outline_color", Colors.Black);
            holder.AddChild(count);
        }
        SetDragPreview(holder);
        return new Godot.Collections.Dictionary { ["items"] = new Godot.Collections.Array<int>(keys), ["zone"] = (int)Zone };
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        DraggedItems(data) is { } keys && CanAccept?.Invoke(this, keys) == true;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (DraggedItems(data) is { } keys) Accepted?.Invoke(this, keys);
    }

    /// <summary>The keys (items and modules) in drag data made by <see cref="_GetDragData"/>, if it is such data.</summary>
    public static IReadOnlyList<int>? DraggedItems(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("items")
            ? dict["items"].AsGodotArray().Select(id => id.AsInt32()).ToList()
            : null;
}
