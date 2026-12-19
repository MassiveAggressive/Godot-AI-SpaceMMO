using System;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Something raw materials strengthen (laser ammunition, rockets, shield, speed) in the <see cref="BoostWindow"/>.
/// Dropping a material that strengthens it, or pressing it, asks which material and how many units to put in. Shows
/// how much of the boost is left (rounds, rockets or real time).
/// </summary>
[GlobalClass]
public partial class BoostCell : Control
{
    public const float CellSize = MaterialCell.CellSize;

    /// <summary>What this strengthens.</summary>
    public MaterialUse Use { get; private set; }
    /// <summary>Some of the boost is left.</summary>
    public bool InUse { get; set; }
    /// <summary>What is left of the boost ("10 atış", "9:41"), or empty.</summary>
    public string Left { get; set; } = "";

    /// <summary>A material that strengthens this was dropped on it.</summary>
    public event Action<BoostCell, MaterialType>? MaterialDropped;
    /// <summary>It was pressed.</summary>
    public event Action<BoostCell>? Pressed;

    private string _icon = "";
    private bool _hovered;

    /// <summary>What it is called ("Lazer", "Roket", "Kalkan", "Hız").</summary>
    public string Title { get; private set; } = "";

    public static BoostCell Create(MaterialUse use)
    {
        var (icon, name) = use switch
        {
            MaterialUse.LaserAmmo => ("Ammo", "Lazer"),
            MaterialUse.Rocket => ("Rocket", "Roket"),
            MaterialUse.Shield => ("Shield", "Kalkan"),
            _ => ("Engine", "Hız"),
        };
        var cell = new BoostCell { Use = use, _icon = icon, Title = name };
        cell.CustomMinimumSize = new Vector2(CellSize, CellSize);
        cell.MouseFilter = MouseFilterEnum.Stop;
        cell.MouseDefaultCursorShape = CursorShape.PointingHand;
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

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        Pressed?.Invoke(this);
        AcceptEvent();
    }

    public override void _Draw()
    {
        var color = UiStyle.Heading;
        foreach (var material in MaterialCatalog.For(Use))
        {
            color = MaterialsWindow.ColorOf(material);
            break;
        }
        var border = InUse ? color : _hovered ? UiStyle.Accent : UiStyle.Edge with { A = 0.55f };
        DrawStyleBox(UiStyle.Box(new Color(0.04f, 0.05f, 0.07f, 0.9f), border, InUse ? 2 : 1, 3), new Rect2(Vector2.Zero, Size));
        if (UiStyle.Icon(_icon) is { } icon)
        {
            var side = Size.X * 0.4f;
            DrawTextureRect(icon, new Rect2(new Vector2((Size.X - side) / 2f, 8f), new Vector2(side, side)), false,
                InUse ? UiStyle.Text : UiStyle.TextDim);
        }
        var font = GetThemeDefaultFont();
        DrawString(font, new Vector2(4, Size.Y - 20), Title, HorizontalAlignment.Center, Size.X - 8, 12, UiStyle.Text);
        DrawString(font, new Vector2(4, Size.Y - 6), InUse ? (Left.Length > 0 ? Left : "Açık") : "+%10",
            HorizontalAlignment.Center, Size.X - 8, 11, InUse ? color : UiStyle.TextDim);
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        MaterialCell.DraggedMaterial(data) is { } material && MaterialCatalog.Get(material).Use == Use;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (MaterialCell.DraggedMaterial(data) is { } material && MaterialCatalog.Get(material).Use == Use)
            MaterialDropped?.Invoke(this, material);
    }
}
