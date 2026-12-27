using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One raw material of the <see cref="BoostWindow"/>: its icon in its color, how many are in the ship's hold and its name.
/// Dragged onto what it strengthens (<see cref="BoostCell"/>) it is put to use. Hovering it shows an info box
/// (<see cref="InfoBox"/>: what it is for, how many are held, what it fetches); a press opens the same box beside it.
/// In the inventory materials are <see cref="ItemCell"/>s like everything else, which a boost takes too (<see cref="DragKey"/>).
/// </summary>
[GlobalClass]
public partial class MaterialCell : Control
{
    public const float CellSize = 72f;

    public MaterialType Material { get; private set; }
    public int Count { get; set; }

    /// <summary>In drag data: the material a boost takes.</summary>
    public const string DragKey = "material";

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
        box.AddThemeStyleboxOverride("panel", UiStyle.Floating(0, 0));
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 8);
        var column = UiKit.Column(3);
        column.AddChild(UiKit.Label(stats.Name, 15, UiStyle.MaterialColor(material)));
        column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        column.AddChild(UiKit.Label(MaterialCell.Use(material), 13, UiStyle.Text, wrap: true));
        column.AddChild(UiKit.Label($"Geminin deposunda: {count:N0}", 13, UiStyle.Amber));
        column.AddChild(UiKit.Label(PriceText(material), 12, UiStyle.TextDim, wrap: true));
        if (stats.Use != MaterialUse.None)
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

    /// <summary>What a unit of it fetches, and where.</summary>
    public static string PriceText(MaterialType type)
    {
        var stats = MaterialCatalog.Get(type);
        return stats.Pirate
            ? $"Değeri: tanesi {stats.Energy} Enerji (yalnızca 5-4'teki karakolda)"
            : $"Değeri: tanesi {UiKit.Money(stats.SellPrice, Currency.Credits)} (istasyonlarda)";
    }

    public override GodotObject _MakeCustomTooltip(string forText) => InfoBox(Material, Count);

    public override void _GuiInput(InputEvent @event)
    {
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
        var color = UiStyle.MaterialColor(Material);
        DrawStyleBox(UiStyle.CellBox(filled: true, _hovered), new Rect2(Vector2.Zero, Size));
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
        var holder = new Control();
        holder.AddChild(new TextureRect
        {
            Texture = UiStyle.Icon("Material"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Size = new Vector2(36, 36),
            Position = new Vector2(-18, -18),
            Modulate = UiStyle.MaterialColor(Material),
        });
        SetDragPreview(holder);
        return new Godot.Collections.Dictionary { [DragKey] = (int)Material };
    }

    /// <summary>The material in drag data made here or by an <see cref="ItemCell"/>, if there is one.</summary>
    public static MaterialType? DraggedMaterial(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is { } dict && dict.ContainsKey(DragKey)
            ? (MaterialType)dict[DragKey].AsInt32()
            : null;
}
