using System;
using System.Collections.Generic;
using Godot;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;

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

    /// <summary>An amount with its currency's name: "1.200 kredi", "600 Eter".</summary>
    public static string Money(long amount, Currency currency) =>
        currency == Currency.Eter ? $"{amount:N0} Eter" : $"{amount:N0} kredi";

    /// <summary>An amount in every currency it has: "1.200 kredi + 600 Eter".</summary>
    public static string Money(Payment amount)
    {
        var parts = new List<string>();
        if (amount.Credits != 0 || (amount.Eter == 0 && amount.Energy == 0)) parts.Add(Money(amount.Credits, Currency.Credits));
        if (amount.Eter != 0) parts.Add(Money(amount.Eter, Currency.Eter));
        if (amount.Energy != 0) parts.Add($"{amount.Energy:N0} Enerji");
        return string.Join(" + ", parts);
    }

    /// <summary>A place in words: "1-1 istasyonu", "Mızrak deposu".</summary>
    public static string PlaceName(HangarState state, Place place) => place.Kind switch
    {
        PlaceKind.Station => $"{MapCatalog.Get(place.Id).Name} istasyonu",
        PlaceKind.Ship => $"{state.ShipName(new ShipId(place.Id))} deposu",
        _ => "Pet deposu",
    };

    /// <summary>
    /// The first requirement not met in words, with the XP towards it: "Lazer 4 gerekir (1.240 / 75.000)". Null when
    /// all are met.
    /// </summary>
    public static string? LockText(SkillState skills, IReadOnlyList<Requirement> needs)
    {
        if (Requirements.Missing(skills, needs) is not { } need) return null;
        var text = Requirements.Text(skills, need);
        return skills.IsOpen(SkillCatalog.Get(need.Skill).Line)
            ? $"{text} ({Math.Floor(skills.XpIn(need.Skill)):N0} / {SkillCatalog.XpFor(need.Skill, need.Level):N0})"
            : text;
    }

    /// <summary>The pilot's mastery of a model in words: "Ustalık 2 / 5 (hasar +%8) · 1.240 / 6.000 deneyim".</summary>
    public static string MasteryText(SkillState skills, ItemType type)
    {
        var level = Mastery.Level(skills, type);
        var text = $"Ustalık {level} / {Mastery.MaxLevel}";
        if (level > 0) text += $" (hasar +%{(Mastery.FactorAt(level) - 1f) * 100:0})";
        return level >= Mastery.MaxLevel ? text : $"{text} · {Math.Floor(Mastery.Xp(skills, type)):N0} / {Mastery.XpFor(level + 1):N0} deneyim";
    }

    /// <summary>A small padlock (over something the skills do not allow yet).</summary>
    public static TextureRect Lock(float size) => new()
    {
        Texture = UiStyle.Icon("Lock"),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(size, size),
        Size = new Vector2(size, size),
        Modulate = UiStyle.TextDim,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    public static Button Button(string text, Action? pressed = null, float minHeight = 26)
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
        grid.AddChild(Label(name, 13, UiStyle.TextDim));
        var label = Label(value, 13, UiStyle.Text);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        grid.AddChild(label);
        return label;
    }

    /// <summary>
    /// A grid of small icon and value pairs, <paramref name="pairs"/> per row (see <see cref="AddIconStat"/>): the
    /// compact panels' layout.
    /// </summary>
    public static GridContainer IconGrid(int pairs = 2)
    {
        var grid = new GridContainer { Columns = pairs * 2 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 3);
        return grid;
    }

    /// <summary>An icon and its value in an <see cref="IconGrid"/>; the tooltip says what it is. Returns the value label.</summary>
    public static Label AddIconStat(GridContainer grid, string icon, Color tint, string tooltip)
    {
        grid.AddChild(new TextureRect
        {
            Texture = UiStyle.Icon(icon),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(14, 14),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            Modulate = tint,
            TooltipText = tooltip,
            MouseFilter = Control.MouseFilterEnum.Pass,
        });
        var label = Label("", 13, UiStyle.Text);
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        label.ClipText = true;
        label.TooltipText = tooltip;
        label.MouseFilter = Control.MouseFilterEnum.Pass;
        grid.AddChild(label);
        return label;
    }

    /// <summary>A value with a thin line under it that fills up (hull, shield, experience).</summary>
    public static (ProgressBar Bar, Label Text) TextBar(Color fill, float height = 16, int fontSize = 12)
    {
        var bar = Bar(fill, height);
        var text = Label("", fontSize);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        text.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        text.OffsetBottom = -BarLine;
        text.GrowVertical = Control.GrowDirection.Both; // a low bar: the text stays centred over the line
        bar.AddChild(text);
        return (bar, text);
    }

    /// <summary>How thick (px) a bar's line is.</summary>
    private const int BarLine = 2;

    /// <summary>A bar: a thin line along the bottom of its <paramref name="height"/>.</summary>
    public static ProgressBar Bar(Color fill, float height = 18)
    {
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, height), MaxValue = 1 };
        bar.AddThemeStyleboxOverride("fill", UiStyle.BottomLine(fill, height, BarLine));
        bar.AddThemeStyleboxOverride("background", UiStyle.BottomLine(UiStyle.Lift with { A = 0.14f }, height, BarLine));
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
