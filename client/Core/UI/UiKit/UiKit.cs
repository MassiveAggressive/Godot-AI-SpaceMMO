using System;
using Godot;

namespace SpaceMMO.Client.UI;

/// <summary>Small builders for window contents made in code (labels, buttons, rows, sunken panels).</summary>
public static class UiKit
{
    public static Label Label(string text = "", int size = 0, Color? color = null, bool wrap = false)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        if (size > 0) label.AddThemeFontSizeOverride("font_size", size);
        if (color is { } c) label.AddThemeColorOverride("font_color", c);
        if (wrap) label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    public static Button Button(string text, Action? pressed = null, float minHeight = 34)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, minHeight),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        if (pressed is not null) button.Pressed += pressed;
        return button;
    }

    public static HBoxContainer Row(int separation = 8)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", separation);
        return row;
    }

    public static VBoxContainer Column(int separation = 6)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", separation);
        return column;
    }

    /// <summary>A sunken panel around <paramref name="content"/>.</summary>
    public static PanelContainer Inset(Control content, float margin = 8)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiStyle.InsetBox(margin));
        panel.AddChild(content);
        return panel;
    }

    /// <summary>A vertical scroll area around <paramref name="content"/> (which fills its width).</summary>
    public static ScrollContainer Scroll(Control content)
    {
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(content);
        return scroll;
    }

    /// <summary>A two-column grid of names and values (see <see cref="AddStat"/>).</summary>
    public static GridContainer StatGrid()
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 3);
        return grid;
    }

    /// <summary>A name and its value as a row of a <see cref="StatGrid"/>; returns the value label.</summary>
    public static Label AddStat(GridContainer grid, string name, string value = "")
    {
        grid.AddChild(Label(name, 14, UiStyle.TextDim));
        var label = Label(value, 14, UiStyle.Text);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        grid.AddChild(label);
        return label;
    }

    public static ProgressBar Bar(Color fill, float height = 18)
    {
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, height), MaxValue = 1 };
        bar.AddThemeStyleboxOverride("fill", UiStyle.Box(fill, radius: 2));
        return bar;
    }

    public static void SetBar(ProgressBar bar, double value, double max)
    {
        bar.MaxValue = Math.Max(max, 1);
        bar.Value = value;
    }

    /// <summary>Removes and frees every child of <paramref name="node"/>.</summary>
    public static void Clear(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
