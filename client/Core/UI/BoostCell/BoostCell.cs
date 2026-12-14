using System;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// Something a raw material strengthens (laser ammunition, rockets, shield, speed) in the materials window. Dropping
/// its material on it puts the material to use; pressing it while in use stops using it. Shows how much of the boost
/// is left (laser shots or minutes).
/// </summary>
[GlobalClass]
public partial class BoostCell : Control
{
    public const float CellSize = 72f;

    /// <summary>The material that strengthens this.</summary>
    public MaterialType Material { get; private set; }
    public bool InUse { get; set; }
    /// <summary>What is left of the boost ("10 atış", "9:41"), or empty.</summary>
    public string Left { get; set; } = "";

    /// <summary>The material was dropped on it, or it was pressed while in use (false: stop).</summary>
    public event Action<BoostCell, bool>? UseChanged;

    private string _icon = "";
    private string _name = "";
    private bool _hovered;

    public static BoostCell Create(MaterialType material)
    {
        var (icon, name) = MaterialCatalog.Get(material).Use switch
        {
            MaterialUse.LaserAmmo => ("Ammo", "Lazer"),
            MaterialUse.Rocket => ("Rocket", "Roket"),
            MaterialUse.Shield => ("Shield", "Kalkan"),
            _ => ("Engine", "Hız"),
        };
        var cell = new BoostCell { Material = material, _icon = icon, _name = name };
        cell.CustomMinimumSize = new Vector2(CellSize, CellSize);
        cell.MouseFilter = MouseFilterEnum.Stop;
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
        var border = InUse ? color : _hovered ? UiStyle.Accent : UiStyle.Edge with { A = 0.55f };
        DrawStyleBox(UiStyle.Box(new Color(0.04f, 0.05f, 0.07f, 0.9f), border, InUse ? 2 : 1, 3), new Rect2(Vector2.Zero, Size));
        if (UiStyle.Icon(_icon) is { } icon)
        {
            var side = Size.X * 0.4f;
            DrawTextureRect(icon, new Rect2(new Vector2((Size.X - side) / 2f, 8f), new Vector2(side, side)), false,
                InUse ? UiStyle.Text : UiStyle.TextDim);
        }
        var font = GetThemeDefaultFont();
        DrawString(font, new Vector2(4, Size.Y - 20), _name, HorizontalAlignment.Center, Size.X - 8, 12, UiStyle.Text);
        DrawString(font, new Vector2(4, Size.Y - 6), InUse ? (Left.Length > 0 ? Left : "Açık") : "+%10",
            HorizontalAlignment.Center, Size.X - 8, 11, InUse ? color : UiStyle.TextDim);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } || !InUse) return;
        UseChanged?.Invoke(this, false);
        AcceptEvent();
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => MaterialCell.DraggedMaterial(data) == Material;

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (MaterialCell.DraggedMaterial(data) == Material) UseChanged?.Invoke(this, true);
    }
}
