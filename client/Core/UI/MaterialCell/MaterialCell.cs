using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One raw material (hold, boost window): its icon in its color, how many the pilot has and its name. A boosting one
/// dragged onto what it strengthens (<see cref="BoostCell"/>) is put to use.
/// </summary>
[GlobalClass]
public partial class MaterialCell : Control
{
    public const float CellSize = 72f;

    public MaterialType Material { get; private set; }
    public int Count { get; set; }

    private bool _hovered;

    public static MaterialCell Create(MaterialType material)
    {
        var cell = new MaterialCell { Material = material };
        cell.CustomMinimumSize = new Vector2(CellSize, CellSize);
        cell.MouseFilter = MouseFilterEnum.Stop;
        if (MaterialCatalog.Get(material).Use != MaterialUse.None) cell.MouseDefaultCursorShape = CursorShape.Drag;
        cell.TooltipText = MaterialCatalog.Get(material).Name;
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
        var color = MaterialsWindow.ColorOf(Material);
        DrawStyleBox(UiStyle.Box(new Color(0.07f, 0.09f, 0.13f, 0.95f), _hovered ? UiStyle.Accent : UiStyle.Edge with { A = 0.55f }, 1, 3),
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
        if (Count <= 0 || MaterialCatalog.Get(Material).Use == MaterialUse.None) return default;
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
        SetDragPreview(holder);
        return new Godot.Collections.Dictionary { ["material"] = (int)Material };
    }

    /// <summary>The material in drag data made by <see cref="_GetDragData"/>, if it is such data.</summary>
    public static MaterialType? DraggedMaterial(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey("material")
            ? (MaterialType)dict["material"].AsInt32()
            : null;
}
