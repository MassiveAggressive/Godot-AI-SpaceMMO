using System;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>
/// One line of the <see cref="WarpMenu"/>: a key hint (null: no room for one either), the text, an icon
/// and a fainter note after it and, when a side panel opens from
/// it, an arrow at the right end. On touch screens the arrow opens that panel; elsewhere hovering the row does.
/// </summary>
public partial class WarpMenuRow : Button
{
    public const float Height = 26f;
    /// <summary>The same for every row, so the panels do not change size with what is written in them; the longest fits.</summary>
    public const float Width = 176f;
    private const int Separation = 6;
    private const float HintWidth = 14f, IconSize = 14f, ArrowWidth = 22f, Margin = 8f;

    /// <summary>The planet or moon whose side panel opens from this row (0: none).</summary>
    public int MapId { get; init; }

    private float _pressedAt;

    public static WarpMenuRow Create(string text, string note, Action chosen, string? hint = null, int mapId = 0,
        bool here = false, Action? opened = null, string icon = "")
    {
        var row = new WarpMenuRow
        {
            MapId = mapId,
            ThemeTypeVariation = UiStyle.MenuRow,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(Width, Height),
        };
        var line = UiKit.Row(Separation);
        line.MouseFilter = MouseFilterEnum.Ignore;
        line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        (line.OffsetLeft, line.OffsetRight) = (Margin, -Margin);
        row.AddChild(line);

        if (hint is not null) Part(line, hint, UiStyle.TextDim with { A = 0.75f }, 11).CustomMinimumSize = new Vector2(HintWidth, 0);
        Part(line, text, here ? UiStyle.Accent : UiStyle.Text);
        if (icon.Length > 0)
            line.AddChild(new TextureRect
            {
                Texture = UiStyle.Icon(icon),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(IconSize, IconSize),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Modulate = UiStyle.TextDim,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        if (note.Length > 0) Part(line, note, UiStyle.TextDim, 12);
        line.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        if (mapId != 0) Part(line, "▸", UiStyle.TextDim, 12);

        row.Pressed += () =>
        {
            if (opened is not null && DisplayServer.IsTouchscreenAvailable() && row._pressedAt > row.Size.X - ArrowWidth) opened();
            else chosen();
        };
        return row;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } button) _pressedAt = button.Position.X;
    }

    /// <summary>A row that cannot be chosen (the planet or moon the ship is on).</summary>
    public WarpMenuRow Dimmed()
    {
        Disabled = true;
        MouseDefaultCursorShape = CursorShape.Arrow;
        Modulate = new Color(1, 1, 1, 0.5f);
        return this;
    }

    private static Label Part(Node line, string text, Color color, int size = 0)
    {
        var label = UiKit.Label(text, size, color);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.SizeFlagsVertical = SizeFlags.Fill;
        label.MouseFilter = MouseFilterEnum.Ignore;
        line.AddChild(label);
        return label;
    }
}
