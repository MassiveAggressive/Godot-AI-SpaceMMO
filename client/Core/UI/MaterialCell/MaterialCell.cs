using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One raw material (hold, boost window): its icon in its color, how many the pilot has and its name. A boosting one
/// dragged onto what it strengthens (<see cref="BoostCell"/>) is put to use. Hovering it shows an info box
/// (<see cref="InfoBox"/>: what it is for, how many are held, what it fetches); a press opens the same box beside it.
/// In the hold window the cells are <see cref="Selectable"/> instead: a press picks it (the window keeps the picks),
/// and a drag carries every picked material of its hold to the other hold.
/// </summary>
[GlobalClass]
public partial class MaterialCell : Control
{
    public const float CellSize = 72f;

    public MaterialType Material { get; private set; }
    public int Count { get; set; }
    /// <summary>Whether a boosting material can be dragged from it onto what it strengthens.</summary>
    public bool Draggable { get; set; } = true;
    /// <summary>
    /// In a hold (ship or pet) of the hold window: a press raises <see cref="Pressed"/> instead of opening the info
    /// box (which still shows on hover), and any material can be dragged to the other hold.
    /// </summary>
    public bool Selectable { get; set; }
    /// <summary>Whether it is in the pet's hold (a drag from there never boosts anything).</summary>
    public bool InPetHold { get; set; }
    /// <summary>Picked in its hold: drawn with an amber frame.</summary>
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            QueueRedraw();
        }
    }
    /// <summary>Shift and Ctrl as they were at the last press (picking a range or one more material).</summary>
    public bool ShiftHeld { get; private set; }
    public bool CtrlHeld { get; private set; }

    /// <summary>A <see cref="Selectable"/> cell was pressed, released or double pressed.</summary>
    public event Action<MaterialCell>? Pressed;
    public event Action<MaterialCell>? Released;
    public event Action<MaterialCell>? DoublePressed;
    /// <summary>The materials a drag from this cell carries (the picked ones of its hold); just its own if none.</summary>
    public Func<MaterialCell, IReadOnlyList<MaterialType>>? DragMaterials;
    /// <summary>Whether materials dragged from a hold may be dropped on this cell, and what to do with them.</summary>
    public Func<Variant, bool>? CanAccept;
    public Action<Variant>? Accept;

    private bool _selected;

    private bool _hovered;
    private PopupPanel? _info;

    public static MaterialCell Create(MaterialType material)
    {
        var cell = new MaterialCell { Material = material };
        cell.CustomMinimumSize = new Vector2(CellSize, CellSize);
        cell.MouseFilter = MouseFilterEnum.Stop;
        if (MaterialCatalog.Get(material).Use != MaterialUse.None) cell.MouseDefaultCursorShape = CursorShape.Drag;
        cell.TooltipText = MaterialCatalog.Get(material).Name; // any text: the box comes from _MakeCustomTooltip
        return cell;
    }

    /// <summary>The info box's fixed size: longer texts scroll inside it.</summary>
    public static readonly Vector2 InfoSize = new(250, 130);

    /// <summary>
    /// The info box of a material: its name in its colour, what it is for, how many are held and its price. It has a
    /// fixed size (<see cref="InfoSize"/>); what does not fit scrolls.
    /// </summary>
    public static Control InfoBox(MaterialType material, int count)
    {
        var stats = MaterialCatalog.Get(material);
        var box = new PanelContainer { CustomMinimumSize = InfoSize, Size = InfoSize, ClipContents = true };
        box.AddThemeStyleboxOverride("panel", UiStyle.Box(new Color(0.05f, 0.07f, 0.1f, 0.97f), MaterialsWindow.ColorOf(material), 1, 4));
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 8);
        var column = UiKit.Column(3);
        column.AddChild(UiKit.Label(stats.Name, 15, MaterialsWindow.ColorOf(material)));
        column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        column.AddChild(UiKit.Label(MaterialsWindow.Use(material), 13, UiStyle.Text, wrap: true));
        column.AddChild(UiKit.Label($"Depoda: {count:N0}", 13, UiStyle.Amber));
        column.AddChild(UiKit.Label(stats.Pirate
            ? $"Değeri: tanesi {stats.Energy} Enerji (yalnızca 5-2'deki karakolda)"
            : $"Değeri: tanesi {UiKit.Money(stats.SellPrice, Currency.Credits)} (istasyonların ticaret noktasında)", 12, UiStyle.TextDim, wrap: true));
        if (!stats.Pirate)
            column.AddChild(UiKit.Label("Güçlendirme penceresinde (T) güçlendireceği şeyin üstüne sürükle.", 12, UiStyle.TextDim, wrap: true));
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        scroll.AddChild(column);
        margin.AddChild(scroll);
        box.AddChild(margin);
        return box;
    }

    public override GodotObject _MakeCustomTooltip(string forText) => InfoBox(Material, Count);

    public override void _GuiInput(InputEvent @event)
    {
        if (Selectable)
        {
            if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button) return;
            if (!button.Pressed) Released?.Invoke(this);
            else
            {
                ShiftHeld = button.ShiftPressed;
                CtrlHeld = button.CtrlPressed || button.MetaPressed;
                if (button.DoubleClick) DoublePressed?.Invoke(this);
                else Pressed?.Invoke(this);
            }
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }) return;
        // A press (not a drag) opens the info box beside the cell.
        _info?.QueueFree();
        _info = new PopupPanel();
        _info.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _info.AddChild(InfoBox(Material, Count));
        AddChild(_info);
        var at = GetScreenPosition() + new Vector2(Size.X + 4, 0);
        _info.Position = new Vector2I((int)at.X, (int)at.Y);
        _info.PopupHide += _info.QueueFree;
        _info.Popup();
        AcceptEvent();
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
        var color = MaterialsWindow.ColorOf(Material);
        var border = _selected ? UiStyle.Amber : _hovered ? UiStyle.Accent : UiStyle.Edge with { A = 0.55f };
        DrawStyleBox(UiStyle.Box(new Color(0.07f, 0.09f, 0.13f, 0.95f), border, _selected ? 2 : 1, 3),
            new Rect2(Vector2.Zero, Size));
        if (UiStyle.Icon("Material") is { } icon)
        {
            var side = Size.X * 0.42f;
            DrawTextureRect(icon, new Rect2(new Vector2((Size.X - side) / 2f, 8f), new Vector2(side, side)), false,
                Count > 0 ? color : color with { A = 0.35f });
        }
        var font = GetThemeDefaultFont();
        DrawString(font, new Vector2(4, 15), Count.ToString("N0"), HorizontalAlignment.Right, Size.X - 8, 13, UiStyle.Amber);
        DrawString(font, new Vector2(4, Size.Y - 6), MaterialCatalog.Get(Material).Name, HorizontalAlignment.Center,
            Size.X - 8, 12, UiStyle.Text);
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (Count <= 0) return default;
        var boosts = Draggable && !InPetHold && MaterialCatalog.Get(Material).Use != MaterialUse.None;
        if (!boosts && !Selectable) return default;
        var materials = DragMaterials?.Invoke(this) is { Count: > 0 } picked ? picked : [Material];
        var preview = new TextureRect
        {
            Texture = UiStyle.Icon("Material"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = new Vector2(36, 36),
            Position = new Vector2(-18, -18),
            Modulate = MaterialsWindow.ColorOf(Material),
        };
        var holder = new Control();
        holder.AddChild(preview);
        if (materials.Count > 1)
        {
            var count = new Label { Text = materials.Count.ToString(), Position = new Vector2(8, 2) };
            count.AddThemeColorOverride("font_color", UiStyle.Amber);
            count.AddThemeFontSizeOverride("font_size", 15);
            count.AddThemeConstantOverride("outline_size", 4);
            count.AddThemeColorOverride("font_outline_color", Colors.Black);
            holder.AddChild(count);
        }
        SetDragPreview(holder);
        var data = new Godot.Collections.Dictionary
        {
            ["materials"] = new Godot.Collections.Array<int>(materials.Select(m => (int)m)),
            ["fromPet"] = InPetHold,
        };
        if (boosts) data["material"] = (int)Material; // what a boost cell takes
        return data;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => CanAccept?.Invoke(data) == true;

    public override void _DropData(Vector2 atPosition, Variant data) => Accept?.Invoke(data);

    /// <summary>The materials dragged from a hold and whether from the pet's, if <paramref name="data"/> is such a drag.</summary>
    public static (IReadOnlyList<MaterialType> Materials, bool FromPet)? DraggedFromHold(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("materials")
            ? (dict["materials"].AsGodotArray().Select(m => (MaterialType)m.AsInt32()).ToList(), dict["fromPet"].AsBool())
            : null;

    /// <summary>The material in drag data made by <see cref="_GetDragData"/>, if it is such data.</summary>
    public static MaterialType? DraggedMaterial(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("material")
            ? (MaterialType)dict["material"].AsInt32()
            : null;
}
