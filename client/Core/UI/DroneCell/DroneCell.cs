using System;
using Godot;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One drone in a grid, drawn like an <see cref="ItemCell"/>: its icon in the middle, its name below and its upgrade
/// level in the top right corner. A press selects it.
/// </summary>
[GlobalClass]
public partial class DroneCell : Control
{
    public OwnedDrone Drone { get; private set; } = null!;
    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            QueueRedraw();
        }
    }

    public event Action<DroneCell>? Pressed;

    private bool _selected;
    private bool _hovered;

    public static DroneCell Create(OwnedDrone drone)
    {
        var cell = new DroneCell { Drone = drone };
        cell.CustomMinimumSize = new Vector2(ItemCell.CellSize, ItemCell.CellSize);
        cell.MouseFilter = MouseFilterEnum.Stop;
        cell.MouseDefaultCursorShape = CursorShape.PointingHand;
        var name = DroneCatalog.Get(drone.Type).Name;
        cell.TooltipText = drone.Level > 0 ? $"{name} +{drone.Level}" : name;
        return cell;
    }

    /// <summary>The color a drone kind is drawn in.</summary>
    public static Color TintOf(DroneType type) => type == DroneType.Sentinel ? UiStyle.Amber : UiStyle.Accent;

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
        var border = Selected ? UiStyle.Amber : _hovered ? UiStyle.Accent : UiStyle.Edge with { A = 0.55f };
        DrawStyleBox(UiStyle.Box(new Color(0.07f, 0.09f, 0.13f, 0.95f), border, Selected ? 2 : 1, 3), new Rect2(Vector2.Zero, Size));
        if (UiStyle.Icon("Drone") is { } icon)
        {
            var side = Size.X * 0.56f;
            DrawTextureRect(icon, new Rect2(new Vector2((Size.X - side) / 2f, 6f), new Vector2(side, side)), false, TintOf(Drone.Type));
        }
        var font = GetThemeDefaultFont();
        DrawString(font, new Vector2(4, Size.Y - 5), DroneCatalog.Get(Drone.Type).Name, HorizontalAlignment.Center,
            Size.X - 8, 11, UiStyle.Text);
        if (Drone.Level > 0)
            DrawString(font, new Vector2(4, 13), $"+{Drone.Level}", HorizontalAlignment.Right, Size.X - 8, 11, UiStyle.Amber);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        Pressed?.Invoke(this);
        AcceptEvent();
    }
}
